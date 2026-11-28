using System.Globalization;
using System.Text.Json.Serialization;

namespace StrataCore.Domain.Documents;

/// <summary>
/// The number of a document version. Every new file is a minor version (0.1, 0.2, ...), and the approval
/// of a document publishes its current file as the next major version (1.0, 2.0, ...).
/// </summary>
[JsonConverter(typeof(VersionNumberJsonConverter))]
public readonly record struct VersionNumber(int Major, int Minor) : IComparable<VersionNumber>
{
    public static readonly VersionNumber Initial = new(0, 1);

    public bool IsMajor => Minor == 0;

    public VersionNumber NextMinor() => new(Major, Minor + 1);

    public VersionNumber NextMajor() => new(Major + 1, 0);

    public int CompareTo(VersionNumber other)
        => Major != other.Major ? Major.CompareTo(other.Major) : Minor.CompareTo(other.Minor);

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}");

    public static bool TryParse(string? value, out VersionNumber number)
    {
        number = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var parts = value.Split('.');

        if (parts.Length != 2 ||
            !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) ||
            !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor) ||
            (major == 0 && minor == 0))
        {
            return false;
        }

        number = new VersionNumber(major, minor);

        return true;
    }

    public static bool operator <(VersionNumber left, VersionNumber right) => left.CompareTo(right) < 0;

    public static bool operator >(VersionNumber left, VersionNumber right) => left.CompareTo(right) > 0;

    public static bool operator <=(VersionNumber left, VersionNumber right) => left.CompareTo(right) <= 0;

    public static bool operator >=(VersionNumber left, VersionNumber right) => left.CompareTo(right) >= 0;
}

/// <summary>
/// A file stored by the content store and ready to become a version of a document.
/// </summary>
/// <param name="FileName">The sanitized name of the file.</param>
/// <param name="ContentType">The media type derived from the extension of the file.</param>
/// <param name="SizeBytes">The size of the file.</param>
/// <param name="Sha256">The lowercase hexadecimal SHA-256 hash of the content.</param>
/// <param name="StorageKey">Where the content store keeps the file.</param>
public sealed record StoredFile(string FileName, string ContentType, long SizeBytes, string Sha256, string StorageKey);

/// <summary>
/// A version of the file of a document. Versions are never changed or deleted: restoring an old
/// version adds a new version pointing to the same content.
/// </summary>
public sealed record DocumentVersion(
    string VersionId,
    VersionNumber Number,
    StoredFile File,
    string AuthorId,
    string AuthorName,
    DateTime CreatedUtc,
    string? Comment);

/// <summary>
/// An exclusive lock taken on a document by a user editing its file. It expires so that a forgotten
/// check-out doesn't block the document forever.
/// </summary>
public sealed record DocumentCheckOut(string UserId, string UserName, DateTime CheckedOutUtc, DateTime ExpiresUtc)
{
    public bool IsActive(DateTime utcNow) => utcNow < ExpiresUtc;
}

internal sealed class VersionNumberJsonConverter : JsonConverter<VersionNumber>
{
    public override VersionNumber Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
        => VersionNumber.TryParse(reader.GetString(), out var number)
            ? number
            : throw new System.Text.Json.JsonException("Invalid version number.");

    public override void Write(System.Text.Json.Utf8JsonWriter writer, VersionNumber value, System.Text.Json.JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString());
}
