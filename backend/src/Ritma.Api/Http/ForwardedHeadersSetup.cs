using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.HttpOverrides;

namespace Ritma.Api.Http;

public static class ForwardedHeadersSetup
{
    private const string Key = "ForwardedHeaders:KnownProxies";

    /// <summary>
    /// Kullanıcının IP ve HTTPS bilgisi yalnızca güvenilen proxy'den alınır: aynı bilgisayar (ASP.NET Core varsayılanı)
    /// ve ForwardedHeaders:KnownProxies listesindeki IP'ler. Listede geçersiz IP varsa uygulama başlamaz.
    /// </summary>
    public static IServiceCollection AddRitmaForwardedHeaders(this IServiceCollection services, IConfiguration config)
    {
        var section = config.GetSection(Key);
        if (!string.IsNullOrEmpty(section.Value))
        {
            throw Invalid(); // liste yerine tek değer yazılmış; yok sayılırsa proxy'ye güvenilmez
        }

        var proxies = section.GetChildren().Select(item => ParseIp(item.Value)).ToList();

        return services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1;
            foreach (var proxy in proxies)
            {
                options.KnownProxies.Add(proxy);
            }
        });
    }

    private static IPAddress ParseIp(string? value)
    {
        // TryParse "10.0.5" değerini 10.0.0.5, "010.0.0.5" değerini 8.0.0.5 olarak okur.
        // IPv4 adresi yazıldığı gibi geri dönmüyorsa kabul edilmez. IPv6 farklı biçimlerde yazılabilir.
        if (IPAddress.TryParse(value, out var ip)
            && (ip.AddressFamily == AddressFamily.InterNetworkV6 || ip.ToString() == value))
        {
            return ip;
        }

        throw Invalid();
    }

    private static InvalidOperationException Invalid() =>
        new($"'{Key}' ayarı geçersiz. Ayar bir liste, her öğesi de tam bir IP adresi olmalı (ör. 10.0.0.5).");
}
