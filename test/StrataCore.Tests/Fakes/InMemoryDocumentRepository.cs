using System.Text.Json;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Documents;

namespace StrataCore.Tests.Fakes;

/// <summary>
/// Stores documents as JSON, like the database does, so that a test can't keep a reference
/// to a stored aggregate and every save goes through serialization.
/// </summary>
public sealed class InMemoryDocumentRepository : IDocumentRepository
{
    private readonly Dictionary<string, string> _documents = [];

    public int Count => _documents.Count;

    public Task<ManagedDocument?> FindAsync(string documentId)
        => Task.FromResult(_documents.TryGetValue(documentId, out var json) ? Deserialize(json) : null);

    public Task SaveAsync(ManagedDocument document)
    {
        _documents[document.DocumentId] = JsonSerializer.Serialize(document);

        return Task.CompletedTask;
    }

    public Task<PagedResult<ManagedDocument>> SearchAsync(DocumentSearchCriteria criteria, DocumentVisibility visibility, PageRequest page)
    {
        var query = _documents.Values.Select(Deserialize).Where(d => IsVisible(d, visibility));

        if (!string.IsNullOrWhiteSpace(criteria.Text))
        {
            query = query.Where(d => d.Title.Contains(criteria.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (criteria.Status is { } status)
        {
            query = query.Where(d => d.Status == status);
        }
        else if (!criteria.IncludeArchived)
        {
            query = query.Where(d => !d.IsArchived);
        }

        if (criteria.Confidentiality is { } confidentiality)
        {
            query = query.Where(d => d.Confidentiality == confidentiality);
        }

        if (!string.IsNullOrWhiteSpace(criteria.Tag))
        {
            query = query.Where(d => d.Tags.Contains(criteria.Tag.Trim().ToLowerInvariant()));
        }

        if (!string.IsNullOrWhiteSpace(criteria.OwnerId))
        {
            query = query.Where(d => d.OwnerId == criteria.OwnerId);
        }

        if (!string.IsNullOrWhiteSpace(criteria.DepartmentId))
        {
            query = query.Where(d => d.DepartmentId == criteria.DepartmentId);
        }

        query = criteria.Sort switch
        {
            DocumentSort.Title => query.OrderBy(d => d.Title, StringComparer.OrdinalIgnoreCase),
            DocumentSort.RecentlyCreated => query.OrderByDescending(d => d.CreatedUtc),
            _ => query.OrderByDescending(d => d.ModifiedUtc),
        };

        var all = query.ToList();

        return Task.FromResult(new PagedResult<ManagedDocument>(
            all.Skip(page.Skip).Take(page.Size).ToList(), all.Count, page.Page, page.Size));
    }

    /// <summary>
    /// Applies <see cref="DocumentVisibility"/> as documented, independently from <see cref="DocumentAccessPolicy.CanView"/>.
    /// </summary>
    public static bool IsVisible(ManagedDocument document, DocumentVisibility visibility)
    {
        if (visibility.Unrestricted)
        {
            return true;
        }

        if (visibility.UserId.Length > 0 && (document.OwnerId == visibility.UserId || document.SharedWithUserIds.Contains(visibility.UserId)))
        {
            return true;
        }

        if (!visibility.IncludesOpenDocuments)
        {
            return false;
        }

        return document.Confidentiality <= ConfidentialityLevel.Internal ||
            (document.Confidentiality == ConfidentialityLevel.Confidential &&
             document.DepartmentId is not null &&
             visibility.DepartmentIds.Contains(document.DepartmentId));
    }

    private static ManagedDocument Deserialize(string json) => JsonSerializer.Deserialize<ManagedDocument>(json)!;
}
