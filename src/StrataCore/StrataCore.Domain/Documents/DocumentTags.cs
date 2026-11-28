using StrataCore.Domain.Common;

namespace StrataCore.Domain.Documents;

/// <summary>
/// Normalizes and validates the tags of a document: lowercase words of letters, digits and dashes.
/// </summary>
public static class DocumentTags
{
    public const int MaxTags = 15;
    public const int MaxLength = 40;

    public static Result<IReadOnlyList<string>> Normalize(IEnumerable<string>? tags)
    {
        var result = new List<string>();

        foreach (var raw in tags ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            // "Annual Report" becomes "annual-report".
            var tag = string.Join('-', raw.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

            if (tag.Length > MaxLength || !tag.All(c => char.IsLetterOrDigit(c) || c == '-'))
            {
                return Error.Validation("Document.TagInvalid", $"The tag '{raw.Trim()}' must have at most {MaxLength} letters, digits or dashes.");
            }

            if (!result.Contains(tag, StringComparer.Ordinal))
            {
                result.Add(tag);
            }
        }

        if (result.Count > MaxTags)
        {
            return Error.Validation("Document.TooManyTags", $"A document can have at most {MaxTags} tags.");
        }

        result.Sort(StringComparer.Ordinal);

        return result;
    }
}
