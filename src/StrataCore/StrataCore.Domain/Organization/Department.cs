using System.Text.Json.Serialization;
using StrataCore.Domain.Common;

namespace StrataCore.Domain.Organization;

/// <summary>
/// A department of the organization: its members can see its confidential documents, and its manager
/// leads it. The manager is always a member.
/// </summary>
public sealed class Department
{
    public const int NameMaxLength = 100;
    public const int CodeMinLength = 2;
    public const int CodeMaxLength = 10;
    public const int DescriptionMaxLength = 1000;
    public const int MaxMembers = 1000;

    [JsonInclude]
    [JsonPropertyName("MemberUserIds")]
    private List<string> _memberUserIds = [];

    [JsonConstructor]
    private Department()
    {
    }

    [JsonInclude]
    public string DepartmentId { get; private set; } = string.Empty;

    [JsonInclude]
    public string Name { get; private set; } = string.Empty;

    /// <summary>A short unique code such as <c>FIN</c> or <c>HR</c>, in uppercase.</summary>
    [JsonInclude]
    public string Code { get; private set; } = string.Empty;

    [JsonInclude]
    public string? Description { get; private set; }

    [JsonInclude]
    public string? ManagerUserId { get; private set; }

    [JsonInclude]
    public DateTime CreatedUtc { get; private set; }

    [JsonInclude]
    public DateTime ModifiedUtc { get; private set; }

    [JsonIgnore]
    public IReadOnlyList<string> MemberUserIds => _memberUserIds;

    public bool HasMember(string userId) => _memberUserIds.Contains(userId, StringComparer.Ordinal);

    public static Result<Department> Create(string? name, string? code, string? description, DateTime utcNow)
    {
        var department = new Department { DepartmentId = Ids.New(), CreatedUtc = utcNow };
        var applied = department.Update(name, code, description, utcNow);

        return applied.Succeeded ? department : Result<Department>.From(applied);
    }

    public Result Update(string? name, string? code, string? description, DateTime utcNow)
    {
        var validName = Text.Required(name, "name", "Department.Name", 2, NameMaxLength);
        var validCode = ValidateCode(code);
        var validDescription = Text.Optional(description, "description", "Department.Description", DescriptionMaxLength);

        var errors = validName.Errors.Concat(validCode.Errors).Concat(validDescription.Errors).ToList();

        if (errors.Count > 0)
        {
            return Result.Failure(errors);
        }

        Name = validName.Value;
        Code = validCode.Value;
        Description = validDescription.Value;
        ModifiedUtc = utcNow;

        return Result.Success();
    }

    public Result AddMember(string userId, DateTime utcNow)
    {
        ArgumentException.ThrowIfNullOrEmpty(userId);

        if (HasMember(userId))
        {
            return Error.Conflict("Department.AlreadyMember", "The user is already a member of the department.");
        }

        if (_memberUserIds.Count >= MaxMembers)
        {
            return Error.Validation("Department.TooManyMembers", $"A department can have at most {MaxMembers} members.");
        }

        _memberUserIds.Add(userId);
        ModifiedUtc = utcNow;

        return Result.Success();
    }

    public Result RemoveMember(string userId, DateTime utcNow)
    {
        if (userId == ManagerUserId)
        {
            return Error.Conflict("Department.RemoveManager", "Assign another manager before removing the manager from the department.");
        }

        if (_memberUserIds.RemoveAll(id => id == userId) == 0)
        {
            return Error.NotFound("Department.NotMember", "The user isn't a member of the department.");
        }

        ModifiedUtc = utcNow;

        return Result.Success();
    }

    /// <summary>
    /// Makes a user the manager of the department, adding them as a member when needed, or removes the manager.
    /// </summary>
    public Result AssignManager(string? userId, DateTime utcNow)
    {
        if (userId is not null && !HasMember(userId))
        {
            var added = AddMember(userId, utcNow);

            if (added.Failed)
            {
                return added;
            }
        }

        ManagerUserId = userId;
        ModifiedUtc = utcNow;

        return Result.Success();
    }

    private static Result<string> ValidateCode(string? code)
    {
        var value = code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (value.Length < CodeMinLength || value.Length > CodeMaxLength || !value.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9'))
        {
            return Error.Validation("Department.CodeInvalid", $"The code must have {CodeMinLength} to {CodeMaxLength} letters or digits.");
        }

        return value;
    }
}
