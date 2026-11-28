using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using StrataCore.Application.Common;
using StrataCore.Application.Documents;
using StrataCore.Domain.Documents;
using StrataCore.Workspace.Api;

namespace StrataCore.Documents.Api;

/// <summary>
/// The document endpoints of the REST API, under <c>api/strata/documents</c>.
/// </summary>
public static class DocumentEndpoints
{
    public static IEndpointRouteBuilder MapDocumentEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapStrataApiGroup("documents");

        group.MapGet(string.Empty, SearchAsync).WithName("StrataSearchDocuments");
        group.MapPost(string.Empty, CreateAsync).WithName("StrataCreateDocument");
        group.MapGet("{id}", GetAsync).WithName("StrataGetDocument");
        group.MapPut("{id}", UpdateAsync).WithName("StrataUpdateDocument");
        group.MapGet("{id}/history", GetHistoryAsync).WithName("StrataGetDocumentHistory");
        group.MapPost("{id}/archive", ArchiveAsync).WithName("StrataArchiveDocument");
        group.MapPost("{id}/unarchive", UnarchiveAsync).WithName("StrataUnarchiveDocument");
        group.MapPost("{id}/shares", ShareAsync).WithName("StrataShareDocument");
        group.MapDelete("{id}/shares/{userId}", UnshareAsync).WithName("StrataUnshareDocument");

        return routes;
    }

    private static async Task<IResult> SearchAsync(
        DocumentService documents,
        string q,
        string status,
        string confidentiality,
        string tag,
        string owner,
        string department,
        bool? includeArchived,
        string sort,
        int? page,
        int? pageSize)
    {
        var criteria = new DocumentSearchCriteria
        {
            Text = q,
            Status = Enum.TryParse<DocumentStatus>(status, ignoreCase: true, out var s) ? s : null,
            Confidentiality = Enum.TryParse<ConfidentialityLevel>(confidentiality, ignoreCase: true, out var c) ? c : null,
            Tag = tag,
            OwnerId = owner,
            DepartmentId = department,
            IncludeArchived = includeArchived ?? false,
            Sort = Enum.TryParse<DocumentSort>(sort, ignoreCase: true, out var o) ? o : DocumentSort.RecentlyModified,
        };

        var result = await documents.SearchAsync(criteria, new PageRequest(page ?? 1, pageSize ?? PageRequest.DefaultSize));

        return TypedResults.Ok(PageResponse<DocumentSummaryResponse>.From(result, DocumentSummaryResponse.From));
    }

    private static async Task<IResult> CreateAsync(DocumentDetailsRequest request, DocumentService documents, ICurrentUserAccessor currentUser)
    {
        if (request is null)
        {
            return TypedResults.BadRequest();
        }

        var result = await documents.CreateAsync(request.ToDetails());

        if (result.Failed)
        {
            return result.ToProblem();
        }

        var user = await currentUser.GetCurrentUserAsync();

        return TypedResults.Created($"/{StrataApi.RoutePrefix}/documents/{result.Value.DocumentId}", DocumentResponse.From(result.Value, user));
    }

    private static async Task<IResult> GetAsync(string id, DocumentService documents, ICurrentUserAccessor currentUser)
        => await ToResponseAsync(await documents.GetAsync(id), currentUser);

    private static async Task<IResult> UpdateAsync(string id, DocumentDetailsRequest request, DocumentService documents, ICurrentUserAccessor currentUser)
    {
        if (request is null)
        {
            return TypedResults.BadRequest();
        }

        return await ToResponseAsync(await documents.UpdateDetailsAsync(id, request.ToDetails()), currentUser);
    }

    private static async Task<IResult> GetHistoryAsync(string id, DocumentService documents)
    {
        var result = await documents.GetAsync(id);

        return result.ToHttpResult(document => document.History.Reverse().Select(DocumentActivityResponse.From).ToList());
    }

    private static async Task<IResult> ArchiveAsync(string id, DocumentService documents, ICurrentUserAccessor currentUser)
        => await ToResponseAsync(await documents.ArchiveAsync(id), currentUser);

    private static async Task<IResult> UnarchiveAsync(string id, DocumentService documents, ICurrentUserAccessor currentUser)
        => await ToResponseAsync(await documents.UnarchiveAsync(id), currentUser);

    private static async Task<IResult> ShareAsync(string id, ShareRequest request, DocumentService documents, ICurrentUserAccessor currentUser)
        => await ToResponseAsync(await documents.ShareAsync(id, request?.User), currentUser);

    private static async Task<IResult> UnshareAsync(string id, string userId, DocumentService documents, ICurrentUserAccessor currentUser)
        => await ToResponseAsync(await documents.UnshareAsync(id, userId), currentUser);

    private static async Task<IResult> ToResponseAsync(StrataCore.Domain.Common.Result<ManagedDocument> result, ICurrentUserAccessor currentUser)
    {
        var user = await currentUser.GetCurrentUserAsync();

        return result.ToHttpResult(document => DocumentResponse.From(document, user));
    }
}
