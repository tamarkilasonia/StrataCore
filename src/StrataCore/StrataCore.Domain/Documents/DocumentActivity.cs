namespace StrataCore.Domain.Documents;

/// <summary>
/// An entry of the audit history of a document.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="UserId">The identifier of the user who did it.</param>
/// <param name="UserName">The name of the user who did it.</param>
/// <param name="OccurredUtc">When it happened.</param>
/// <param name="Details">A short description, such as the version number or the rejection reason.</param>
public sealed record DocumentActivity(
    DocumentActivityKind Kind,
    string UserId,
    string UserName,
    DateTime OccurredUtc,
    string? Details = null);
