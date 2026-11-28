using System.Security.Cryptography;
using StrataCore.Application.Common;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Documents;

/// <summary>
/// The use cases of the files of a document: uploading versions, checking out, restoring and downloading.
/// </summary>
public sealed class DocumentVersioningService
{
    private readonly DocumentService _documentService;
    private readonly IDocumentContentStore _contentStore;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly TimeProvider _timeProvider;
    private readonly DocumentStorageOptions _options;

    public DocumentVersioningService(
        DocumentService documentService,
        IDocumentContentStore contentStore,
        ICurrentUserAccessor currentUserAccessor,
        TimeProvider timeProvider,
        DocumentStorageOptions options)
    {
        _documentService = documentService;
        _contentStore = contentStore;
        _currentUserAccessor = currentUserAccessor;
        _timeProvider = timeProvider;
        _options = options;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Validates and stores a file, then adds it as the next version of the document. The stored content
    /// is removed again when the document refuses the version.
    /// </summary>
    public async Task<Result<DocumentVersion>> UploadAsync(
        string documentId,
        string fileName,
        long length,
        Stream content,
        string? comment,
        bool checkIn,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        var authorized = await FindEditableAsync(documentId);

        if (authorized.Failed)
        {
            return Result<DocumentVersion>.From(authorized);
        }

        var safeName = FileUploadPolicy.SanitizeFileName(fileName);
        var header = new byte[FileUploadPolicy.HeaderLength];
        var headerLength = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        var contentType = FileUploadPolicy.Validate(safeName, length, header.AsMemory(0, headerLength), _options.MaxFileSizeBytes);

        if (contentType.Failed)
        {
            return Result<DocumentVersion>.From(contentType);
        }

        var storageKey = $"{documentId}/{Ids.New()}";
        string sha256;
        long size;

        using (var hashing = new HashingStream(new ConcatenatedStream(header.AsMemory(0, headerLength), content), _options.MaxFileSizeBytes))
        {
            try
            {
                await _contentStore.SaveAsync(storageKey, hashing, cancellationToken);
            }
            catch (FileTooLargeException)
            {
                await _contentStore.DeleteAsync(storageKey, CancellationToken.None);

                return Error.Validation("File.TooLarge", $"The file is larger than the limit of {_options.MaxFileSizeBytes / (1024 * 1024)} MB.");
            }

            sha256 = hashing.GetHash();
            size = hashing.BytesRead;
        }

        var file = new StoredFile(safeName, contentType.Value, size, sha256, storageKey);
        DocumentVersion? added = null;

        var result = await _documentService.EditAsync(documentId, (document, user) =>
        {
            var version = document.AddVersion(file, comment, user.Actor, UtcNow, checkIn);
            added = version.Succeeded ? version.Value : null;

            return version;
        });

        if (result.Failed)
        {
            await _contentStore.DeleteAsync(storageKey, CancellationToken.None);

            return Result<DocumentVersion>.From(result);
        }

        return added!;
    }

    public Task<Result<ManagedDocument>> CheckOutAsync(string documentId)
        => _documentService.EditAsync(documentId, (document, user) => document.CheckOutFor(user.Actor, UtcNow, _options.CheckOutDuration));

    /// <summary>
    /// Releases a check-out. A document manager can release the check-out of someone else.
    /// </summary>
    public Task<Result<ManagedDocument>> ReleaseCheckOutAsync(string documentId)
        => _documentService.EditAsync(documentId, (document, user) =>
            document.ReleaseCheckOut(user.Actor, UtcNow, force: user.Has(Capability.ManageAllDocuments)));

    public async Task<Result<DocumentVersion>> RestoreAsync(string documentId, VersionNumber number)
    {
        DocumentVersion? restored = null;

        var result = await _documentService.EditAsync(documentId, (document, user) =>
        {
            var version = document.RestoreVersion(number, user.Actor, UtcNow);
            restored = version.Succeeded ? version.Value : null;

            return version;
        });

        return result.Succeeded ? restored! : Result<DocumentVersion>.From(result);
    }

    /// <summary>
    /// Opens a version of a document visible to the current user, the current one when <paramref name="number"/> is null.
    /// </summary>
    public async Task<Result<(DocumentVersion Version, Stream Content)>> OpenAsync(string documentId, VersionNumber? number, CancellationToken cancellationToken = default)
    {
        var found = await _documentService.GetAsync(documentId);

        if (found.Failed)
        {
            return Result<(DocumentVersion, Stream)>.From(found);
        }

        var version = number is { } n ? found.Value.FindVersion(n) : found.Value.CurrentVersion;

        if (version is null)
        {
            return Error.NotFound("Document.VersionNotFound", "The document has no such version.");
        }

        var content = await _contentStore.OpenReadAsync(version.File.StorageKey, cancellationToken);

        if (content is null)
        {
            return Error.NotFound("Document.ContentMissing", "The content of this version is missing from the storage.");
        }

        return (version, content);
    }

    private async Task<Result> FindEditableAsync(string documentId)
    {
        var found = await _documentService.GetAsync(documentId);

        if (found.Failed)
        {
            return found;
        }

        var user = await _currentUserAccessor.GetCurrentUserAsync();

        return DocumentAccessPolicy.CanEdit(found.Value, user) ? Result.Success() : DocumentErrors.EditForbidden;
    }

    private sealed class FileTooLargeException : IOException
    {
    }

    /// <summary>
    /// Reads a stream while computing its SHA-256 hash, and fails once more than the limit was read.
    /// </summary>
    private sealed class HashingStream : Stream
    {
        private readonly Stream _inner;
        private readonly long _limit;
        private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        public HashingStream(Stream inner, long limit)
        {
            _inner = inner;
            _limit = limit;
        }

        public long BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => BytesRead;
            set => throw new NotSupportedException();
        }

        public string GetHash() => Convert.ToHexStringLower(_hash.GetHashAndReset());

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            var read = _inner.Read(buffer);
            Track(buffer[..read]);

            return read;
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await _inner.ReadAsync(buffer, cancellationToken);
            Track(buffer.Span[..read]);

            return read;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hash.Dispose();
            }

            base.Dispose(disposing);
        }

        private void Track(ReadOnlySpan<byte> data)
        {
            BytesRead += data.Length;

            if (BytesRead > _limit)
            {
                throw new FileTooLargeException();
            }

            _hash.AppendData(data);
        }
    }

    /// <summary>
    /// Reads the bytes already read from a stream, then the rest of the stream.
    /// </summary>
    private sealed class ConcatenatedStream : Stream
    {
        private readonly Stream _rest;
        private ReadOnlyMemory<byte> _head;

        public ConcatenatedStream(ReadOnlyMemory<byte> head, Stream rest)
        {
            _head = head;
            _rest = rest;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            if (_head.Length > 0)
            {
                return ReadHead(buffer);
            }

            return _rest.Read(buffer);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (_head.Length > 0)
            {
                return ValueTask.FromResult(ReadHead(buffer.Span));
            }

            return _rest.ReadAsync(buffer, cancellationToken);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int ReadHead(Span<byte> buffer)
        {
            var count = Math.Min(buffer.Length, _head.Length);
            _head.Span[..count].CopyTo(buffer);
            _head = _head[count..];

            return count;
        }
    }
}
