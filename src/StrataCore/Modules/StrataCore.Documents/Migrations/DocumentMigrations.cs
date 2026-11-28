using OrchardCore.Data.Migration;
using StrataCore.Documents.Indexes;
using StrataCore.Domain.Common;
using StrataCore.Domain.Documents;
using YesSql.Sql;

namespace StrataCore.Documents.Migrations;

/// <summary>
/// Creates the index tables of the documents, with database indexes matching the queries of
/// <see cref="Services.YesSqlDocumentRepository"/>.
/// </summary>
public sealed class DocumentMigrations : DataMigration
{
    public async Task<int> CreateAsync()
    {
        await SchemaBuilder.CreateMapIndexTableAsync<StrataDocumentIndex>(table => table
            .Column<string>(nameof(StrataDocumentIndex.DocumentKey), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDocumentIndex.Title), column => column.WithLength(ManagedDocument.TitleMaxLength))
            .Column<string>(nameof(StrataDocumentIndex.SearchTitle), column => column.WithLength(ManagedDocument.TitleMaxLength))
            .Column<int>(nameof(StrataDocumentIndex.Status))
            .Column<int>(nameof(StrataDocumentIndex.Confidentiality))
            .Column<string>(nameof(StrataDocumentIndex.OwnerId), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDocumentIndex.DepartmentId), column => column.Nullable().WithLength(Ids.Length))
            .Column<string>(nameof(StrataDocumentIndex.Category), column => column.Nullable().WithLength(ManagedDocument.CategoryMaxLength))
            .Column<DateTime>(nameof(StrataDocumentIndex.CreatedUtc))
            .Column<DateTime>(nameof(StrataDocumentIndex.ModifiedUtc)),
            collection: StrataCollections.Documents);

        // Finds a document by its identifier.
        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentIndex>(table => table
            .CreateIndex("IDX_StrataDocumentIndex_DocumentKey", "DocumentKey"),
            collection: StrataCollections.Documents);

        // Lists the documents of a status, the most recently changed first.
        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentIndex>(table => table
            .CreateIndex("IDX_StrataDocumentIndex_Status_Modified", "Status", "ModifiedUtc", "DocumentId"),
            collection: StrataCollections.Documents);

        // Applies the access rules: the documents of an owner, or of a confidentiality and department.
        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentIndex>(table => table
            .CreateIndex("IDX_StrataDocumentIndex_Owner", "OwnerId", "Status", "DocumentId"),
            collection: StrataCollections.Documents);

        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentIndex>(table => table
            .CreateIndex("IDX_StrataDocumentIndex_Access", "Confidentiality", "DepartmentId", "DocumentId"),
            collection: StrataCollections.Documents);

        await SchemaBuilder.CreateMapIndexTableAsync<StrataDocumentTagIndex>(table => table
            .Column<string>(nameof(StrataDocumentTagIndex.DocumentKey), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDocumentTagIndex.Tag), column => column.WithLength(DocumentTags.MaxLength)),
            collection: StrataCollections.Documents);

        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentTagIndex>(table => table
            .CreateIndex("IDX_StrataDocumentTagIndex_Tag", "Tag", "DocumentId"),
            collection: StrataCollections.Documents);

        await SchemaBuilder.CreateMapIndexTableAsync<StrataDocumentShareIndex>(table => table
            .Column<string>(nameof(StrataDocumentShareIndex.DocumentKey), column => column.WithLength(Ids.Length))
            .Column<string>(nameof(StrataDocumentShareIndex.UserId), column => column.WithLength(Ids.Length)),
            collection: StrataCollections.Documents);

        await SchemaBuilder.AlterIndexTableAsync<StrataDocumentShareIndex>(table => table
            .CreateIndex("IDX_StrataDocumentShareIndex_UserId", "UserId", "DocumentId"),
            collection: StrataCollections.Documents);

        return 1;
    }
}
