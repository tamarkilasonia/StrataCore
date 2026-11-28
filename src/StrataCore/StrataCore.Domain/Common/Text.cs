namespace StrataCore.Domain.Common;

/// <summary>
/// Validation helpers for the free text entered by users.
/// </summary>
public static class Text
{
    /// <summary>
    /// Trims a value and collapses its inner runs of white space, returning <see langword="null"/> when nothing is left.
    /// </summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// Returns whether a value contains control characters, which are never valid in names and titles.
    /// </summary>
    public static bool HasControlCharacters(string value) => value.Any(char.IsControl);

    /// <summary>
    /// Validates a required, single line value and returns its normalized form.
    /// </summary>
    public static Result<string> Required(string? value, string field, string code, int minLength, int maxLength)
    {
        var normalized = Normalize(value);

        if (normalized is null)
        {
            return Error.Validation($"{code}Required", $"The {field} is required.");
        }

        if (normalized.Length < minLength || normalized.Length > maxLength)
        {
            return Error.Validation($"{code}Length", $"The {field} must have between {minLength} and {maxLength} characters.");
        }

        if (HasControlCharacters(normalized))
        {
            return Error.Validation($"{code}Invalid", $"The {field} contains invalid characters.");
        }

        return normalized;
    }

    /// <summary>
    /// Validates an optional, multi line value, keeping its line breaks, and returns its trimmed form.
    /// </summary>
    public static Result<string?> Optional(string? value, string field, string code, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result<string?>.Success(null);
        }

        var trimmed = value.Trim();

        if (trimmed.Length > maxLength)
        {
            return Error.Validation($"{code}Length", $"The {field} must have at most {maxLength} characters.");
        }

        if (trimmed.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t'))
        {
            return Error.Validation($"{code}Invalid", $"The {field} contains invalid characters.");
        }

        return trimmed;
    }
}
