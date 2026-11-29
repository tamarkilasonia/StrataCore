using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;

namespace StrataCore.Application.Analytics;

/// <summary>
/// The figures of a document, read from the index tables without loading the document.
/// </summary>
public sealed record DocumentFact(DocumentStatus Status, ConfidentialityLevel Confidentiality, string? DepartmentId, DateTime CreatedUtc);

/// <summary>
/// The figures of an approval request.
/// </summary>
public sealed record ApprovalFact(ApprovalStatus Status, DateTime SubmittedUtc, DateTime? CompletedUtc, DateTime? DueUtc);

/// <summary>
/// Reads the facts the dashboard aggregates.
/// </summary>
public interface IAnalyticsDataSource
{
    /// <summary>Returns the facts of the documents in <paramref name="visibility"/>.</summary>
    Task<IReadOnlyList<DocumentFact>> GetDocumentFactsAsync(DocumentVisibility visibility);

    /// <summary>Returns the pending requests and the requests submitted since <paramref name="sinceUtc"/>.</summary>
    Task<IReadOnlyList<ApprovalFact>> GetApprovalFactsAsync(DateTime sinceUtc);

    /// <summary>Returns the names of the departments, by identifier.</summary>
    Task<IReadOnlyDictionary<string, string>> GetDepartmentNamesAsync();
}

public sealed record DailyCount(DateOnly Day, int Count);

public sealed record NamedCount(string Name, int Count);

/// <summary>
/// The dashboard of a user: the documents they can see, and the activity of the approval workflows.
/// </summary>
public sealed record Dashboard(
    int PeriodDays,
    int TotalDocuments,
    int CreatedInPeriod,
    IReadOnlyList<NamedCount> ByStatus,
    IReadOnlyList<NamedCount> ByConfidentiality,
    IReadOnlyList<NamedCount> ByDepartment,
    IReadOnlyList<DailyCount> CreatedPerDay,
    int PendingApprovals,
    int OverdueApprovals,
    int ApprovedInPeriod,
    int RejectedInPeriod,
    double? ApprovalRate,
    double? AverageReviewHours);

public sealed class DashboardService
{
    public const int MaxPeriodDays = 365;

    private readonly IAnalyticsDataSource _dataSource;
    private readonly ICurrentUserAccessor _currentUserAccessor;
    private readonly TimeProvider _timeProvider;

    public DashboardService(IAnalyticsDataSource dataSource, ICurrentUserAccessor currentUserAccessor, TimeProvider timeProvider)
    {
        _dataSource = dataSource;
        _currentUserAccessor = currentUserAccessor;
        _timeProvider = timeProvider;
    }

    public async Task<Result<Dashboard>> GetAsync(int periodDays = 30)
    {
        var user = await _currentUserAccessor.GetCurrentUserAsync();

        if (!user.Has(Capability.AccessWorkspace))
        {
            return Error.Forbidden("Dashboard.Forbidden", "You can't access the workspace.");
        }

        periodDays = Math.Clamp(periodDays, 1, MaxPeriodDays);
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var documents = await _dataSource.GetDocumentFactsAsync(DocumentAccessPolicy.VisibilityFor(user));
        var approvals = await _dataSource.GetApprovalFactsAsync(now.Date.AddDays(1 - periodDays));
        var departments = await _dataSource.GetDepartmentNamesAsync();

        return DashboardCalculator.Calculate(documents, approvals, departments, now, periodDays);
    }
}

/// <summary>
/// Aggregates the facts of the dashboard. A pure function, so that every figure is tested.
/// </summary>
public static class DashboardCalculator
{
    public static Dashboard Calculate(
        IReadOnlyList<DocumentFact> documents,
        IReadOnlyList<ApprovalFact> approvals,
        IReadOnlyDictionary<string, string> departmentNames,
        DateTime utcNow,
        int periodDays)
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(approvals);
        ArgumentNullException.ThrowIfNull(departmentNames);

        var firstDay = DateOnly.FromDateTime(utcNow).AddDays(1 - periodDays);
        var periodStart = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        var createdByDay = documents
            .Where(d => d.CreatedUtc >= periodStart)
            .GroupBy(d => DateOnly.FromDateTime(d.CreatedUtc))
            .ToDictionary(g => g.Key, g => g.Count());

        var perDay = Enumerable.Range(0, periodDays)
            .Select(i => firstDay.AddDays(i))
            .Select(day => new DailyCount(day, createdByDay.GetValueOrDefault(day)))
            .ToList();

        var closedInPeriod = approvals
            .Where(a => a.CompletedUtc >= periodStart && a.Status is ApprovalStatus.Approved or ApprovalStatus.Rejected)
            .ToList();

        var approved = closedInPeriod.Count(a => a.Status == ApprovalStatus.Approved);
        var rejected = closedInPeriod.Count - approved;

        return new Dashboard(
            periodDays,
            documents.Count,
            perDay.Sum(d => d.Count),
            CountBy(documents, d => d.Status.ToString(), Enum.GetNames<DocumentStatus>()),
            CountBy(documents, d => d.Confidentiality.ToString(), Enum.GetNames<ConfidentialityLevel>()),
            documents
                .Where(d => d.DepartmentId is not null)
                .GroupBy(d => departmentNames.GetValueOrDefault(d.DepartmentId!, "Unknown department"))
                .Select(g => new NamedCount(g.Key, g.Count()))
                .OrderByDescending(c => c.Count)
                .ThenBy(c => c.Name, StringComparer.Ordinal)
                .ToList(),
            perDay,
            approvals.Count(a => a.Status == ApprovalStatus.Pending),
            approvals.Count(a => a.Status == ApprovalStatus.Pending && a.DueUtc < utcNow),
            approved,
            rejected,
            closedInPeriod.Count == 0 ? null : Math.Round(approved / (double)closedInPeriod.Count, 3),
            closedInPeriod.Count == 0 ? null : Math.Round(closedInPeriod.Average(a => (a.CompletedUtc!.Value - a.SubmittedUtc).TotalHours), 1));
    }

    /// <summary>
    /// Counts the facts by key, listing every expected key, even without facts, in their order.
    /// </summary>
    private static List<NamedCount> CountBy<T>(IEnumerable<T> facts, Func<T, string> key, IEnumerable<string> keys)
    {
        var counts = facts.GroupBy(key).ToDictionary(g => g.Key, g => g.Count());

        return keys.Select(k => new NamedCount(k, counts.GetValueOrDefault(k))).ToList();
    }
}
