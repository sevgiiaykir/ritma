using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace Ritma.Api.Tests.Postgres;

/// <summary>"Testing" ortamında, verileri test veritabanında tutan API.</summary>
public class PostgresFactory : RitmaFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:Ritma", TestDatabase.ConnectionString);
    }
}

[Collection("Postgres")]
public sealed class PostgresApiTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        if (TestDatabase.SkipReason is null)
        {
            await (await TestDatabase.ResetAsync()).DisposeAsync();
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [PostgresFact]
    public async Task RegisterThenRestart_LoginStillWorks()
    {
        using (var first = new PostgresFactory())
        {
            await first.RegisterAsync("kalici@test.tr");
        }

        using var second = new PostgresFactory();
        var login = await second.NewClient().PostJsonAsync("/api/auth/login", new { email = "kalici@test.tr", password = "parola123" });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [PostgresFact]
    public async Task ClientAndAppointment_SurviveRestart()
    {
        string clientId;
        using (var first = new PostgresFactory())
        {
            var http = await first.RegisterAsync("kalici@test.tr");
            var created = await http.PostJsonAsync("/api/clients",
                new { fullName = "Şule Çelik", birthDate = "1990-05-01", gender = "Female", phone = "05321234567" });
            clientId = (await created.ReadJsonAsync()).GetProperty("id").GetString()!;
            var appointment = await http.PostJsonAsync("/api/appointments",
                new { clientId, start = "2026-12-02T10:00:00+03:00", end = "2026-12-02T10:50:00+03:00" });
            Assert.Equal(HttpStatusCode.Created, appointment.StatusCode);
        }

        using var second = new PostgresFactory();
        var again = second.NewClient();
        await again.PostJsonAsync("/api/auth/login", new { email = "kalici@test.tr", password = "parola123" });
        var client = await (await again.GetAsync($"/api/clients/{clientId}")).ReadJsonAsync();
        var list = await (await again.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync();

        Assert.Equal("Şule Çelik", client.GetProperty("client").GetProperty("fullName").GetString());
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal(clientId, item.GetProperty("clientId").GetString());
        Assert.Equal("2026-12-02T10:00:00+03:00", item.GetProperty("start").GetString());
        Assert.Equal("2026-12-02T10:50:00+03:00", item.GetProperty("end").GetString());
        Assert.Equal("Şule Çelik", item.GetProperty("clientName").GetString());
    }

    [PostgresFact]
    public async Task ConcurrentBookingsSameSlot_OneSucceeds()
    {
        using var factory = new PostgresFactory();
        var provider = await factory.RegisterAsync("kalici@test.tr");
        var slug = (await (await provider.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("slug").GetString()!;

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => factory.NewClient().PostJsonAsync(
            $"/api/public/providers/{slug}/bookings",
            new { start = "2026-12-02T09:00:00+03:00", fullName = $"Danışan {i}", phone = $"053344455{i:00}", email = $"d{i}@test.tr" })));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.All(responses.Where(r => !r.IsSuccessStatusCode), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
    }
}
