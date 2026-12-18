using System.Data.Common;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Http;

/// <summary>
/// Uygulama çalışırken oluşan veritabanı hatalarını (bağlantı kopması, zaman aşımı vb.) 503 ve sabit bir Türkçe
/// mesaja çevirir. İstisna nesnesi, mesajı, istek yolu ve sorgusu loga ya da yanıta verilmez: Npgsql mesajları
/// sunucu ve kullanıcı adı içerebilir, yol da iptal anahtarı taşıyabilir. Development'taki hata sayfasına da düşmez.
/// </summary>
public sealed class DatabaseErrorMiddleware(RequestDelegate next, ILoggerFactory loggerFactory)
{
    public const string Title = "Şu anda işleminizi tamamlayamıyoruz. Lütfen biraz sonra tekrar deneyin.";

    private readonly ILogger _logger = loggerFactory.CreateLogger("Ritma.Database");

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (DbException ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogError("İstek sırasında veritabanı hatası ({Method}): {Reason}", context.Request.Method, DatabaseErrors.Describe(ex));
            if (context.Response.HasStarted)
            {
                context.Abort();
                return;
            }

            context.Response.Clear();
            await Problems.WriteAsync(context, StatusCodes.Status503ServiceUnavailable, Title);
        }
    }
}
