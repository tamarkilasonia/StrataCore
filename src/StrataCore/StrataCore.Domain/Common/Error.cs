namespace StrataCore.Domain.Common;

/// <summary>
/// The category of a business error, used by the API layer to choose a status code.
/// </summary>
public enum ErrorKind
{
    /// <summary>The input breaks a validation rule.</summary>
    Validation,

    /// <summary>The requested resource doesn't exist, or isn't visible to the caller.</summary>
    NotFound,

    /// <summary>The operation conflicts with the current state of the resource.</summary>
    Conflict,

    /// <summary>The caller isn't allowed to perform the operation.</summary>
    Forbidden,
}

/// <summary>
/// A business error with a stable, machine readable code and a human readable message.
/// </summary>
/// <param name="Code">A stable identifier such as <c>Document.TitleRequired</c>.</param>
/// <param name="Message">A message describing the error.</param>
/// <param name="Kind">The category of the error.</param>
public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorKind.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorKind.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorKind.Conflict);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorKind.Forbidden);

    public override string ToString() => $"{Code}: {Message}";
}
