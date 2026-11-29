using Ritma.Core.Services;

namespace Ritma.Api.Http;

/// <summary>Hata yanıtları: { title, status, errors?, detail? } — title her zaman Türkçe.</summary>
public static class Problems
{
    public const string ContentType = "application/problem+json";

    public static IResult Create(int status, string title, IReadOnlyDictionary<string, string>? errors = null, object? detail = null)
    {
        var body = new Dictionary<string, object?> { ["title"] = title, ["status"] = status };
        if (errors is not null)
        {
            body["errors"] = errors;
        }

        if (detail is not null)
        {
            body["detail"] = detail;
        }

        return Results.Json(body, statusCode: status, contentType: ContentType);
    }

    public static IResult From(Error error) => error.Kind switch
    {
        ErrorKind.Validation => Create(StatusCodes.Status400BadRequest, error.Title, error.Fields),
        ErrorKind.NotFound => Create(StatusCodes.Status404NotFound, error.Title),
        ErrorKind.Conflict => Create(StatusCodes.Status409Conflict, error.Title, error.Fields, error.Detail),
        ErrorKind.Unauthorized => Create(StatusCodes.Status401Unauthorized, error.Title),
        _ => Create(StatusCodes.Status500InternalServerError, "Beklenmeyen bir hata oluştu."),
    };

    public static IResult ToHttp<T>(this Result<T> result, Func<T, object> map) =>
        result.IsSuccess ? Results.Ok(map(result.Value!)) : From(result.Error!);

    public static async Task WriteAsync(HttpContext context, int status, string title)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = ContentType;
        await context.Response.WriteAsJsonAsync(new { title, status }, (System.Text.Json.JsonSerializerOptions?)null, ContentType);
    }
}
