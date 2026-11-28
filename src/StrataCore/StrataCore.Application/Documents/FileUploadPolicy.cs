using System.Text;
using StrataCore.Domain.Common;

namespace StrataCore.Application.Documents;

/// <summary>
/// The limits of the files uploaded as document versions.
/// </summary>
public sealed class DocumentStorageOptions
{
    /// <summary>The largest accepted file, 25 MB by default.</summary>
    public long MaxFileSizeBytes { get; set; } = 25 * 1024 * 1024;

    /// <summary>How long a check-out lasts, 8 hours by default.</summary>
    public TimeSpan CheckOutDuration { get; set; } = TimeSpan.FromHours(8);
}

/// <summary>
/// Validates uploaded files. Only office, PDF, image and text formats are accepted, the media type is derived
/// from the extension instead of trusting the client, and the first bytes must match the format of the
/// extension, so that an executable or script renamed to <c>.pdf</c> is rejected.
/// </summary>
public static class FileUploadPolicy
{
    public const int HeaderLength = 8192;
    public const int MaxFileNameLength = 150;

    private static readonly byte[] s_pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] s_zip = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] s_ole = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] s_png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] s_jpeg = [0xFF, 0xD8, 0xFF];

    private static readonly Dictionary<string, (string ContentType, Func<ReadOnlyMemory<byte>, bool> Matches)> s_formats =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ("application/pdf", h => StartsWith(h, s_pdf)),
            [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", h => StartsWith(h, s_zip)),
            [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", h => StartsWith(h, s_zip)),
            [".pptx"] = ("application/vnd.openxmlformats-officedocument.presentationml.presentation", h => StartsWith(h, s_zip)),
            [".odt"] = ("application/vnd.oasis.opendocument.text", h => StartsWith(h, s_zip)),
            [".ods"] = ("application/vnd.oasis.opendocument.spreadsheet", h => StartsWith(h, s_zip)),
            [".doc"] = ("application/msword", h => StartsWith(h, s_ole)),
            [".xls"] = ("application/vnd.ms-excel", h => StartsWith(h, s_ole)),
            [".ppt"] = ("application/vnd.ms-powerpoint", h => StartsWith(h, s_ole)),
            [".png"] = ("image/png", h => StartsWith(h, s_png)),
            [".jpg"] = ("image/jpeg", h => StartsWith(h, s_jpeg)),
            [".jpeg"] = ("image/jpeg", h => StartsWith(h, s_jpeg)),
            [".txt"] = ("text/plain", IsText),
            [".csv"] = ("text/csv", IsText),
            [".md"] = ("text/markdown", IsText),
        };

    public static IEnumerable<string> AllowedExtensions => s_formats.Keys.Order(StringComparer.Ordinal);

    /// <summary>
    /// Returns a file name safe to store and to send back in a download: no folders, no control or
    /// reserved characters, and a bounded length that keeps the extension.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        var name = Path.GetFileName((fileName ?? string.Empty).Replace('\\', '/'));
        var builder = new StringBuilder(name.Length);

        foreach (var c in name)
        {
            builder.Append(char.IsControl(c) || "<>:\"/\\|?*".Contains(c, StringComparison.Ordinal) ? '_' : c);
        }

        name = builder.ToString().Trim().Trim('.');

        if (name.Length > MaxFileNameLength)
        {
            var extension = Path.GetExtension(name);
            name = string.Concat(name.AsSpan(0, MaxFileNameLength - extension.Length), extension);
        }

        return name;
    }

    /// <summary>
    /// Validates a file from its name, size and first bytes, and returns the media type to store it with.
    /// </summary>
    public static Result<string> Validate(string fileName, long sizeBytes, ReadOnlyMemory<byte> header, long maxSizeBytes)
    {
        var extension = Path.GetExtension(fileName);

        if (string.IsNullOrEmpty(Path.GetFileNameWithoutExtension(fileName)))
        {
            return Error.Validation("File.NameRequired", "The file has no name.");
        }

        if (!s_formats.TryGetValue(extension, out var format))
        {
            return Error.Validation("File.TypeNotAllowed", $"Files of type '{extension}' are not accepted. Accepted types: {string.Join(", ", AllowedExtensions)}.");
        }

        if (sizeBytes <= 0)
        {
            return Error.Validation("File.Empty", "The file is empty.");
        }

        if (sizeBytes > maxSizeBytes)
        {
            return Error.Validation("File.TooLarge", $"The file is larger than the limit of {maxSizeBytes / (1024 * 1024)} MB.");
        }

        if (!format.Matches(header))
        {
            return Error.Validation("File.ContentMismatch", $"The content of the file doesn't match the '{extension}' format.");
        }

        return format.ContentType;
    }

    private static bool StartsWith(ReadOnlyMemory<byte> header, byte[] signature) => header.Span.StartsWith(signature);

    // Text files must not contain NUL bytes, which only binary content has.
    private static bool IsText(ReadOnlyMemory<byte> header) => !header.Span.Contains((byte)0);
}
