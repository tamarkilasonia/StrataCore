using System.Linq.Expressions;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Documents.Indexes;
using StrataCore.Domain.Documents;
using StrataCore.Workspace.Data;
using YesSql;
using YesSql.Services;

namespace StrataCore.Documents.Services;

/// <summary>
/// Stores the documents in their own YesSql collection, and applies <see cref="DocumentVisibility"/>
/// in the database so that a page never holds a document the user can't see.
/// </summary>
public sealed class YesSqlDocumentRepository : IDocumentRepository
{
    private readonly ISession _session;

    public YesSqlDocumentRepository(ISession session)
    {
        _session = session;
    }

    public Task<ManagedDocument> FindAsync(string documentId)
        => _session
            .Query<ManagedDocument, StrataDocumentIndex>(x => x.DocumentKey == documentId, collection: StrataCollections.Documents)
            .FirstOrDefaultAsync();

    public async Task SaveAsync(ManagedDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        // Staged only: the use case commits with 'IUnitOfWork', together with the other aggregates it changed.
        await _session.SaveAsync(document, checkConcurrency: true, collection: StrataCollections.Documents);
    }

    public async Task<PagedResult<ManagedDocument>> SearchAsync(DocumentSearchCriteria criteria, DocumentVisibility visibility, PageRequest page)
    {
        ArgumentNullException.ThrowIfNull(criteria);
        ArgumentNullException.ThrowIfNull(visibility);
        ArgumentNullException.ThrowIfNull(page);

        var documents = _session.Query<ManagedDocument>(collection: StrataCollections.Documents);

        if (!string.IsNullOrWhiteSpace(criteria.Tag))
        {
            var tag = criteria.Tag.Trim().ToLowerInvariant();
            documents = documents.With<StrataDocumentTagIndex>(x => x.Tag == tag);
        }

        var query = documents.With<StrataDocumentIndex>();

        var visibilityFilter = await BuildVisibilityFilterAsync(visibility);

        if (visibilityFilter is not null)
        {
            query = query.Where(visibilityFilter);
        }

        if (!string.IsNullOrWhiteSpace(criteria.Text))
        {
            var text = criteria.Text.Trim().ToLowerInvariant();
            query = query.Where(x => x.SearchTitle.Contains(text));
        }

        if (criteria.Status is { } status)
        {
            var value = (int)status;
            query = query.Where(x => x.Status == value);
        }
        else if (!criteria.IncludeArchived)
        {
            const int archived = (int)DocumentStatus.Archived;
            query = query.Where(x => x.Status != archived);
        }

        if (criteria.Confidentiality is { } confidentiality)
        {
            var value = (int)confidentiality;
            query = query.Where(x => x.Confidentiality == value);
        }

        if (!string.IsNullOrWhiteSpace(criteria.OwnerId))
        {
            var ownerId = criteria.OwnerId;
            query = query.Where(x => x.OwnerId == ownerId);
        }

        if (!string.IsNullOrWhiteSpace(criteria.DepartmentId))
        {
            var departmentId = criteria.DepartmentId;
            query = query.Where(x => x.DepartmentId == departmentId);
        }

        query = criteria.Sort switch
        {
            DocumentSort.Title => query.OrderBy(x => x.SearchTitle).ThenBy(x => x.DocumentKey),
            DocumentSort.RecentlyCreated => query.OrderByDescending(x => x.CreatedUtc).ThenBy(x => x.DocumentKey),
            _ => query.OrderByDescending(x => x.ModifiedUtc).ThenBy(x => x.DocumentKey),
        };

        var total = await query.CountAsync();
        var items = await query.Skip(page.Skip).Take(page.Size).ListAsync();

        return new PagedResult<ManagedDocument>(items.ToList(), total, page.Page, page.Size);
    }

    /// <summary>
    /// Returns the index rows of the documents in <paramref name="visibility"/>, without loading the documents,
    /// for aggregations such as the dashboard.
    /// </summary>
    public async Task<IReadOnlyList<StrataDocumentIndex>> ListIndexRowsAsync(DocumentVisibility visibility)
    {
        ArgumentNullException.ThrowIfNull(visibility);

        var filter = await BuildVisibilityFilterAsync(visibility);

        var query = filter is null
            ? _session.QueryIndex<StrataDocumentIndex>(collection: StrataCollections.Documents)
            : _session.QueryIndex(filter, collection: StrataCollections.Documents);

        return (await query.ListAsync()).ToList();
    }

    /// <summary>
    /// Translates <see cref="DocumentVisibility"/> to a predicate, or returns <see langword="null"/> when everything is visible.
    /// </summary>
    private async Task<Expression<Func<StrataDocumentIndex, bool>>> BuildVisibilityFilterAsync(DocumentVisibility visibility)
    {
        if (visibility.Unrestricted)
        {
            return null;
        }

        if (string.IsNullOrEmpty(visibility.UserId))
        {
            return x => x.DocumentKey == null;
        }

        var userId = visibility.UserId;
        var predicates = new List<Expression<Func<StrataDocumentIndex, bool>>>
        {
            x => x.OwnerId == userId,
        };

        var sharedDocumentIds = (await _session
            .QueryIndex<StrataDocumentShareIndex>(x => x.UserId == userId, collection: StrataCollections.Documents)
            .ListAsync())
            .Select(x => x.DocumentKey)
            .ToArray();

        if (sharedDocumentIds.Length > 0)
        {
            predicates.Add(x => x.DocumentKey.IsIn(sharedDocumentIds));
        }

        if (visibility.IncludesOpenDocuments)
        {
            const int internalLevel = (int)ConfidentialityLevel.Internal;
            predicates.Add(x => x.Confidentiality <= internalLevel);

            if (visibility.DepartmentIds.Count > 0)
            {
                const int confidential = (int)ConfidentialityLevel.Confidential;
                var departmentIds = visibility.DepartmentIds.ToArray();
                predicates.Add(x => x.Confidentiality == confidential && x.DepartmentId.IsIn(departmentIds));
            }
        }

        return PredicateBuilder.Or(predicates);
    }
}
