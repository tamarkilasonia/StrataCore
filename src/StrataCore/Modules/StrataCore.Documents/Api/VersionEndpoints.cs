using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using StrataCore.Application.Documents;
using StrataCore.Domain.Documents;
using StrataCore.Workspace.Api;

namespace StrataCore.Documents.Api;

/// <summary>
/// The file endpoints of the REST API: versions, check-out and download.
/// </summary>
public static class VersionEndpoints
{
    public static IEndpointRouteBuilder MapVersionEndpoints(this IEndpointRouteBuilder routes)
    {
        var group = routes.MapStrataApiGroup("documents");

        group.MapGet("{id}/versions", ListAsync).WithName("StrataListVersions");
        group.MapPost("{id}/versions", UploadAsync).WithName("StrataUploadVersion");
        group.MapPost("{id}/versions/{number}/restore", RestoreAsync).WithName("StrataRestoreVersion");
        group.MapGet("{id}/versions/{number}/content", DownloadAsync).WithName("StrataDownloadVersion");
        group.MapGet("{id}/content", DownloadCurrentAsync).WithName("StrataDownloadCurrentVersion");
        group.MapPost("{id}/checkout", CheckOutAsync).WithName("StrataCheckOutDocument");
        group.MapDelete("{id}/checkout", ReleaseCheckOutAsync).WithName("StrataReleaseCheckOut");

        return routes;
    }

    private static async Task<IResult> ListAsync(string id, DocumentService documents)
        => (await documents.GetAsync(id)).ToHttpResult(d => d.Versions.Reverse().Select(VersionResponse.From).ToList());

    private static async Task<IResult> UploadAsync(string id, IFormFile file, HttpRequest request, DocumentVersioningService versioning)
    {
        if (file is null)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["File.Required"] = ["A file is required."] });
        }

        var form = await request.ReadFormAsync();
        var checkIn = bool.TryParse(form["checkIn"], out var value) && value;

        await using var stream = file.OpenReadStream();
        var result = await versioning.UploadAsync(id, file.FileName, file.Length, stream, form["comment"], checkIn, request.HttpContext.RequestAborted);

        return result.Succeeded
            ? TypedResults.Created($"/{StrataApi.RoutePrefix}/documents/{id}/versions/{result.Value.Number}/content", VersionResponse.From(result.Value))
            : result.ToProblem();
    }

    private static async Task<IResult> RestoreAsync(string id, string number, DocumentVersioningService versioning)
    {
        if (!VersionNumber.TryParse(number, out var parsed))
        {
            return TypedResults.NotFound();
        }

        return (await versioning.RestoreAsync(id, parsed)).ToHttpResult(VersionResponse.From);
    }

    private static async Task<IResult> DownloadAsync(string id, string number, DocumentVersioningService versioning, HttpContext context)
        => VersionNumber.TryParse(number, out var parsed)
            ? await SendVersionAsync(id, parsed, versioning, context)
            : TypedResults.NotFound();

    private static Task<IResult> DownloadCurrentAsync(string id, DocumentVersioningService versioning, HttpContext context)
        => SendVersionAsync(id, null, versioning, context);

    internal static async Task<IResult> SendVersionAsync(string id, VersionNumber? number, DocumentVersioningService versioning, HttpContext context)
    {
        var opened = await versioning.OpenAsync(id, number, context.RequestAborted);

        if (opened.Failed)
        {
            return opened.ToProblem();
        }

        var (version, content) = opened.Value;

        // Never let a browser render an uploaded file in the origin of the site.
        context.Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";

        return TypedResults.File(
            content,
            version.File.ContentType,
            version.File.FileName,
            entityTag: new EntityTagHeaderValue($"\"{version.File.Sha256}\""));
    }

    private static async Task<IResult> CheckOutAsync(string id, DocumentVersioningService versioning)
        => (await versioning.CheckOutAsync(id)).ToHttpResult(d => CheckOutResponse.From(d.CheckOut));

    private static async Task<IResult> ReleaseCheckOutAsync(string id, DocumentVersioningService versioning)
        => (await versioning.ReleaseCheckOutAsync(id)).ToHttpResult(_ => new { released = true });
}

public sealed record VersionResponse(
    string Number,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    string AuthorName,
    DateTime CreatedUtc,
    string Comment,
    bool IsMajor)
{
    public static VersionResponse From(DocumentVersion version) => new(
        version.Number.ToString(),
        version.File.FileName,
        version.File.ContentType,
        version.File.SizeBytes,
        version.File.Sha256,
        version.AuthorName,
        version.CreatedUtc,
        version.Comment,
        version.Number.IsMajor);
}

public sealed record CheckOutResponse(string UserId, string UserName, DateTime CheckedOutUtc, DateTime ExpiresUtc)
{
    public static CheckOutResponse From(DocumentCheckOut checkOut)
        => new(checkOut.UserId, checkOut.UserName, checkOut.CheckedOutUtc, checkOut.ExpiresUtc);
}
