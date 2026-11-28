using StrataCore.Domain.Documents;
using YesSql.Indexes;

namespace StrataCore.Documents.Indexes;

/// <summary>
/// One row per document, holding the columns documents are filtered and sorted by.
/// </summary>
public sealed class StrataDocumentIndex : MapIndex
{
    public string DocumentKey { get; set; }

    public string Title { get; set; }

    /// <summary>The title in lowercase, so that searches ignore case on every database.</summary>
    public string SearchTitle { get; set; }

    public int Status { get; set; }

    public int Confidentiality { get; set; }

    public string OwnerId { get; set; }

    public string DepartmentId { get; set; }

    public string Category { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime ModifiedUtc { get; set; }
}

/// <summary>
/// One row per tag of a document.
/// </summary>
public sealed class StrataDocumentTagIndex : MapIndex
{
    public string DocumentKey { get; set; }

    public string Tag { get; set; }
}

/// <summary>
/// One row per user a document is shared with.
/// </summary>
public sealed class StrataDocumentShareIndex : MapIndex
{
    public string DocumentKey { get; set; }

    public string UserId { get; set; }
}

public sealed class StrataDocumentIndexProvider : IndexProvider<ManagedDocument>
{
    public StrataDocumentIndexProvider()
    {
        CollectionName = StrataCollections.Documents;
    }

    public override void Describe(DescribeContext<ManagedDocument> context)
    {
        context.For<StrataDocumentIndex>()
            .ExclusiveToDocumentType()
            .SingleRecordPerDocument()
            .Map(document => new StrataDocumentIndex
            {
                DocumentKey = document.DocumentId,
                Title = document.Title,
                SearchTitle = document.Title.ToLowerInvariant(),
                Status = (int)document.Status,
                Confidentiality = (int)document.Confidentiality,
                OwnerId = document.OwnerId,
                DepartmentId = document.DepartmentId,
                Category = document.Category,
                CreatedUtc = document.CreatedUtc,
                ModifiedUtc = document.ModifiedUtc,
            });

        context.For<StrataDocumentTagIndex>()
            .ExclusiveToDocumentType()
            .Map(document => document.Tags.Select(tag => new StrataDocumentTagIndex
            {
                DocumentKey = document.DocumentId,
                Tag = tag,
            }));

        context.For<StrataDocumentShareIndex>()
            .ExclusiveToDocumentType()
            .Map(document => document.SharedWithUserIds.Select(userId => new StrataDocumentShareIndex
            {
                DocumentKey = document.DocumentId,
                UserId = userId,
            }));
    }
}
