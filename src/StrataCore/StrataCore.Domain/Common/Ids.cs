using System.Security.Cryptography;

namespace StrataCore.Domain.Common;

/// <summary>
/// Generates the identifiers of the aggregates: 26 lowercase base-32 characters, URL safe and hard to guess.
/// </summary>
public static class Ids
{
    public const int Length = 26;

    private const string Alphabet = "0123456789abcdefghjkmnpqrstvwxyz";

    public static string New() => RandomNumberGenerator.GetString(Alphabet, Length);

    /// <summary>
    /// Returns whether a value has the shape of an identifier, to reject malformed input before querying the store.
    /// </summary>
    public static bool IsValid(string? value)
    {
        if (value is null || value.Length != Length)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!Alphabet.Contains(c, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }
}
