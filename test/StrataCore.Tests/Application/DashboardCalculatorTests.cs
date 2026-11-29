using StrataCore.Application.Analytics;
using StrataCore.Domain.Approvals;
using StrataCore.Domain.Documents;

namespace StrataCore.Tests.Application;

public sealed class DashboardCalculatorTests
{
    private static readonly DateTime s_now = new(2026, 9, 30, 15, 0, 0, DateTimeKind.Utc);

    private static DocumentFact Doc(DocumentStatus status, int daysAgo, ConfidentialityLevel level = ConfidentialityLevel.Internal, string? department = null)
        => new(status, level, department, s_now.AddDays(-daysAgo));

    [Fact]
    public void Calculate_Documents_CountsByStatusConfidentialityAndDepartment()
    {
        var dashboard = DashboardCalculator.Calculate(
            [
                Doc(DocumentStatus.Draft, 1, department: "fin"),
                Doc(DocumentStatus.Draft, 2, ConfidentialityLevel.Restricted, "fin"),
                Doc(DocumentStatus.Approved, 40, department: "hr"),
                Doc(DocumentStatus.Archived, 100),
            ],
            [],
            new Dictionary<string, string> { ["fin"] = "Finance" },
            s_now,
            30);

        Assert.Equal(4, dashboard.TotalDocuments);
        Assert.Equal(2, dashboard.CreatedInPeriod);
        Assert.Equal(2, dashboard.ByStatus.Single(c => c.Name == "Draft").Count);
        Assert.Equal(0, dashboard.ByStatus.Single(c => c.Name == "InReview").Count);
        Assert.Equal(Enum.GetNames<DocumentStatus>(), dashboard.ByStatus.Select(c => c.Name));
        Assert.Equal(1, dashboard.ByConfidentiality.Single(c => c.Name == "Restricted").Count);
        Assert.Equal([new NamedCount("Finance", 2), new NamedCount("Unknown department", 1)], dashboard.ByDepartment);
    }

    [Fact]
    public void Calculate_CreatedPerDay_FillsEveryDayOfThePeriod()
    {
        var dashboard = DashboardCalculator.Calculate([Doc(DocumentStatus.Draft, 0), Doc(DocumentStatus.Draft, 0), Doc(DocumentStatus.Draft, 6)], [], new Dictionary<string, string>(), s_now, 7);

        Assert.Equal(7, dashboard.CreatedPerDay.Count);
        Assert.Equal(new DateOnly(2026, 9, 24), dashboard.CreatedPerDay[0].Day);
        Assert.Equal([1, 0, 0, 0, 0, 0, 2], dashboard.CreatedPerDay.Select(d => d.Count));
    }

    [Fact]
    public void Calculate_Approvals_RateCycleTimeAndOverdue()
    {
        var dashboard = DashboardCalculator.Calculate(
            [],
            [
                new ApprovalFact(ApprovalStatus.Approved, s_now.AddDays(-3), s_now.AddDays(-3).AddHours(10), null),
                new ApprovalFact(ApprovalStatus.Approved, s_now.AddDays(-2), s_now.AddDays(-2).AddHours(20), null),
                new ApprovalFact(ApprovalStatus.Rejected, s_now.AddDays(-1), s_now.AddDays(-1).AddHours(30), null),
                new ApprovalFact(ApprovalStatus.Cancelled, s_now.AddDays(-1), s_now, null),
                new ApprovalFact(ApprovalStatus.Pending, s_now.AddDays(-5), null, s_now.AddHours(-1)),
                new ApprovalFact(ApprovalStatus.Pending, s_now.AddDays(-1), null, s_now.AddHours(5)),
            ],
            new Dictionary<string, string>(),
            s_now,
            30);

        Assert.Equal(2, dashboard.PendingApprovals);
        Assert.Equal(1, dashboard.OverdueApprovals);
        Assert.Equal(2, dashboard.ApprovedInPeriod);
        Assert.Equal(1, dashboard.RejectedInPeriod);
        Assert.Equal(0.667, dashboard.ApprovalRate);
        Assert.Equal(20, dashboard.AverageReviewHours);
    }

    [Fact]
    public void Calculate_NoClosedReviews_HasNoRate()
    {
        var dashboard = DashboardCalculator.Calculate([], [], new Dictionary<string, string>(), s_now, 30);

        Assert.Null(dashboard.ApprovalRate);
        Assert.Null(dashboard.AverageReviewHours);
    }
}
