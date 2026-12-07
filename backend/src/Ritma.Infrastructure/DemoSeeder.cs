using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Ritma.Core.Data;
using Ritma.Infrastructure.Postgres;
using Ritma.Core;
using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Infrastructure;

/// <summary>
/// Geliştirme ortamında denemek için hazır hesap: demo@ritma.local / demo1234.
/// Hesap yoksa kurulur, varsa korunur (bellek modunda veriler her açılışta boş olduğu için her seferinde kurulur).
/// </summary>
public static class DemoSeeder
{
    public const string Email = "demo@ritma.local";
    public const string Password = "demo1234";

    private static readonly (string Name, DateOnly BirthDate, Gender Gender, string Phone, string? Email)[] Clients =
    [
        ("Ayşe Demir", new DateOnly(1988, 3, 14), Gender.Female, "05321000001", "ayse.demir@ornek.tr"),
        ("Mehmet Kaya", new DateOnly(1979, 11, 2), Gender.Male, "05321000002", null),
        ("Zeynep Arslan", new DateOnly(1995, 7, 21), Gender.Female, "05321000003", "zeynep@ornek.tr"),
        ("Can Yıldız", new DateOnly(1990, 1, 30), Gender.Male, "05321000004", null),
        ("Elif Şahin", new DateOnly(1985, 9, 9), Gender.Female, "05321000005", "elif@ornek.tr"),
        ("Burak Öztürk", new DateOnly(1992, 5, 17), Gender.Male, "05321000006", null),
        ("Şule Çelik", new DateOnly(1999, 12, 5), Gender.Female, "05321000007", "sule@ornek.tr"),
        ("Deniz Aydın", new DateOnly(1983, 4, 26), Gender.Unspecified, "05321000008", null),
    ];

    // (gün farkı, saat, dakika, süre dk, müşteri sırası, sonradan verilecek durum)
    private static readonly (int Day, int Hour, int Minute, int Minutes, int Client, AppointmentStatus? Status)[] Plan =
    [
        (-3, 10, 0, 50, 0, AppointmentStatus.Attended),
        (-3, 14, 0, 50, 1, AppointmentStatus.NoShow),
        (-2, 11, 0, 50, 2, AppointmentStatus.Attended),
        (-1, 9, 30, 50, 3, AppointmentStatus.Attended),
        (0, 10, 0, 50, 4, null),
        (0, 13, 30, 50, 5, null),
        (0, 15, 0, 30, 6, null),
        (1, 9, 0, 50, 7, null),
        (1, 11, 0, 50, 0, AppointmentStatus.Cancelled),
        (2, 10, 0, 50, 1, null),
        (3, 14, 0, 60, 2, null),
        (5, 10, 0, 50, 3, null),
        (7, 9, 0, 50, 4, null),
        (9, 16, 0, 45, 5, null),
        (13, 11, 0, 50, 6, null),
    ];

    /// <summary>Demo hesabı yoksa hesabı ve verilerini kurar; varsa hiçbir şeye dokunmaz.</summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        if (await sp.GetRequiredService<IProviderStore>().FindByEmailAsync(Email) is not null)
        {
            return;
        }

        var registered = await sp.GetRequiredService<ProviderService>().RegisterAsync(Email, Password, "Demo Danışman");
        if (registered.IsSuccess)
        {
            await SeedDataAsync(sp, registered.Value!.Id);
        }
    }

    /// <summary>
    /// Yalnızca veritabanı modunda, açıkça istenince (--reset-demo-data): demo hesabının müşteri ve randevularını
    /// silip bugüne göre yeniden kurar. Hesap kaydı ve oturumlar korunur; diğer hesaplara dokunulmaz.
    /// </summary>
    public static async Task ResetAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var demo = await sp.GetRequiredService<IProviderStore>().FindByEmailAsync(Email);
        if (demo is null)
        {
            await SeedAsync(services);
            logger.LogInformation("Demo hesabı yoktu; yeniden kuruldu.");
            return;
        }

        var (clients, appointments) = await PostgresDemoReset.DeleteDataAsync(sp.GetRequiredService<NpgsqlDataSource>(), demo.Id);
        await SeedDataAsync(sp, demo.Id);
        logger.LogInformation(
            "Demo verisi sıfırlandı: {Clients} müşteri ve {Appointments} randevu silinip yeniden kuruldu.", clients, appointments);
    }

    private static async Task SeedDataAsync(IServiceProvider sp, Guid providerId)
    {
        var clients = sp.GetRequiredService<ClientService>();
        var appointments = sp.GetRequiredService<AppointmentService>();
        var clock = sp.GetRequiredService<TimeProvider>();

        var clientIds = new List<Guid>();
        foreach (var c in Clients)
        {
            clientIds.Add((await clients.CreateAsync(providerId, c.Name, c.BirthDate, c.Gender, c.Phone, c.Email)).Value!.Id);
        }

        var today = RitmaTime.Today(clock);
        var now = clock.GetUtcNow();
        foreach (var p in Plan)
        {
            var start = RitmaTime.At(today.AddDays(p.Day), new TimeOnly(p.Hour, p.Minute));
            var created = await appointments.CreateAsync(providerId, clientIds[p.Client], start, start.AddMinutes(p.Minutes));
            if (!created.IsSuccess || p.Status is not { } status)
            {
                continue;
            }

            // Geldi/Gelmedi yalnızca geçmiş randevuya verilebilir; geçmişte değilse planlı kalır.
            if (status == AppointmentStatus.Cancelled || start <= now)
            {
                await appointments.ChangeStatusAsync(providerId, created.Value!.Id, status);
            }
        }
    }
}
