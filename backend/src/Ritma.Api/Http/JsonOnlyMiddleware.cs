namespace Ritma.Api.Http;

/// <summary>
/// /api altındaki POST ve PUT istekleri yalnızca JSON kabul eder. Başka bir sitenin formu ya da basit isteği
/// JSON gönderemediği için bu kural SameSite=Lax çerezle birlikte CSRF'e karşı koruma sağlar.
/// </summary>
public static class JsonOnlyMiddleware
{
    public static IApplicationBuilder UseJsonOnlyApi(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var request = context.Request;
        var isWrite = HttpMethods.IsPost(request.Method) || HttpMethods.IsPut(request.Method);
        if (isWrite && request.Path.StartsWithSegments("/api") && !request.HasJsonContentType())
        {
            await Problems.WriteAsync(context, StatusCodes.Status415UnsupportedMediaType, "İstek JSON olmalı.");
            return;
        }

        await next();
    });
}
