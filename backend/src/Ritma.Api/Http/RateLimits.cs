using System.Threading.RateLimiting;

namespace Ritma.Api.Http;

public static class RateLimits
{
    public const string Strict = "strict";

    /// <summary>Kayıt, giriş (Google adımları dahil) ve linkten randevu alma: IP başına dakikada N istek (RateLimiting:PermitPerMinute).</summary>
    public static IServiceCollection AddRitmaRateLimits(this IServiceCollection services, IConfiguration config)
    {
        var permits = config.GetValue("RateLimiting:PermitPerMinute", 10);

        return services.AddRateLimiter(options =>
        {
            options.AddPolicy(Strict, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permits,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));

            options.OnRejected = (context, _) => new ValueTask(Problems.WriteAsync(
                context.HttpContext,
                StatusCodes.Status429TooManyRequests,
                "Çok fazla deneme yaptınız, lütfen biraz bekleyin."));
        });
    }
}
