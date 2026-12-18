namespace Ritma.Frontend.Security;

/// <summary>
/// Bütün yanıtlara (sayfalar, statik dosyalar ve proxy'den geçen API yanıtları) tarayıcı güvenlik başlıklarını ekler.
/// </summary>
public static class SecurityHeaders
{
    /// <summary>
    /// HSTS süresi: bir yıl. Alt alan adlarını kapsamaz (azurewebsites.net adresinin alt alanları bize ait değil).
    /// </summary>
    public const string HstsValue = "max-age=31536000";

    public static IApplicationBuilder UseRitmaSecurityHeaders(this IApplicationBuilder app, bool isProduction)
    {
        return app.Use(async (context, next) =>
        {
            // Proxy yanıt başlıklarını sonradan yazdığı için başlıklar yanıt başlamadan hemen önce eklenir.
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                // Tarayıcı dosya türünü tahmin etmez; JS ve CSS yalnızca bildirilen türüyle çalışır.
                headers["X-Content-Type-Options"] = "nosniff";
                // Sayfalar başka sitelerin çerçevesinde açılamaz; tarayıcı testleri aynı adresten çerçeve kullanır.
                headers["X-Frame-Options"] = "SAMEORIGIN";
                // İptal linkindeki anahtar, dışarıdan yüklenen yazı tiplerine adres bilgisiyle gitmez.
                headers["Referrer-Policy"] = "same-origin";
                if (isProduction)
                {
                    // HTTPS Azure'da yük dengeleyicide sonlanır; uygulama isteğin şemasını göremediği için
                    // başlık yayında her yanıta eklenir. Tarayıcılar HTTP üzerinden gelen HSTS başlığını yok sayar.
                    headers["Strict-Transport-Security"] = HstsValue;
                }

                return Task.CompletedTask;
            });

            await next();
        });
    }
}
