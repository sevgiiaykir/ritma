using System.Net;
using System.Text.Json;

namespace Ritma.Api.Tests;

public class PublicBookingTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public PublicBookingTests(RitmaFactory factory) => _factory = factory;

    // Saat: Salı 2026-12-01 09:00 +03:00. Varsayılan Pzt–Cum 09:00–17:00, seans 50 dk.
    private const string Dec2At9 = "2026-12-02T09:00:00+03:00";

    private async Task<(HttpClient Provider, string Slug)> SetupAsync()
    {
        var name = $"Test {Guid.NewGuid():N}";
        var provider = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr", name);
        var slug = (await (await provider.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("slug").GetString()!;
        return (provider, slug);
    }

    private static object Booking(string start, string phone = "05334445566", string name = "Mehmet Kaya") =>
        new { start, fullName = name, phone, email = "mehmet@test.tr" };

    private async Task<JsonElement> Dec2StartsAsync(string slug)
    {
        var slots = await (await _factory.NewClient().GetAsync($"/api/public/providers/{slug}/slots")).ReadJsonAsync();
        return slots.EnumerateArray().Single(d => d.GetProperty("date").GetString() == "2026-12-02").GetProperty("starts");
    }

    [Fact]
    public async Task Provider_ReturnsNameAndSessionLength()
    {
        var (_, slug) = await SetupAsync();

        var body = await (await _factory.NewClient().GetAsync($"/api/public/providers/{slug}")).ReadJsonAsync();

        Assert.StartsWith("Test ", body.GetProperty("displayName").GetString());
        Assert.Equal(50, body.GetProperty("sessionLengthMinutes").GetInt32());
    }

    [Fact]
    public async Task Slots_Returns14Days_WithoutBusy()
    {
        var (provider, slug) = await SetupAsync();
        var clientId = (await (await provider.PostJsonAsync("/api/clients",
            new { fullName = "A", birthDate = "1990-01-01", gender = "Male", phone = "05321111111" })).ReadJsonAsync()).GetProperty("id").GetString();
        await provider.PostJsonAsync("/api/appointments",
            new { clientId, start = "2026-12-02T09:50:00+03:00", end = "2026-12-02T10:40:00+03:00" });

        var slots = await (await _factory.NewClient().GetAsync($"/api/public/providers/{slug}/slots")).ReadJsonAsync();
        var dec2 = (await Dec2StartsAsync(slug)).EnumerateArray().Select(s => s.GetString()).ToList();

        Assert.Equal(14, slots.GetArrayLength());
        Assert.Equal("2026-12-01", slots[0].GetProperty("date").GetString());
        Assert.Contains(Dec2At9, dec2);
        Assert.DoesNotContain("2026-12-02T09:50:00+03:00", dec2);
    }

    [Fact]
    public async Task Book_ThenSlotDisappears_AndAppearsInProviderList()
    {
        var (provider, slug) = await SetupAsync();

        var response = await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(Dec2At9, body.GetProperty("start").GetString());
        Assert.Equal("2026-12-02T09:50:00+03:00", body.GetProperty("end").GetString());
        Assert.Matches("^https?://[^/]+/r/iptal/[A-Za-z0-9_-]{43}$", body.GetProperty("cancelUrl").GetString());
        Assert.DoesNotContain(Dec2At9, (await Dec2StartsAsync(slug)).EnumerateArray().Select(s => s.GetString()));
        var list = await (await provider.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync();
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal("BookingLink", item.GetProperty("source").GetString());
        Assert.Equal("Mehmet Kaya", item.GetProperty("clientName").GetString());
    }

    [Fact]
    public async Task Book_SamePhoneAndName_LinksExistingClient_AndShowsBookedDetails()
    {
        var (provider, slug) = await SetupAsync();
        var existingId = (await (await provider.PostJsonAsync("/api/clients",
            new { fullName = "Mehmet Kaya", birthDate = "1985-01-01", gender = "Male", phone = "05334445566" })).ReadJsonAsync()).GetProperty("id").GetString();

        await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9, "+90 533 444 55 66", "MEHMET  kaya"));

        var clients = await (await provider.GetAsync("/api/clients")).ReadJsonAsync();
        var client = Assert.Single(clients.EnumerateArray());
        Assert.Equal(existingId, client.GetProperty("id").GetString());
        Assert.Equal(JsonValueKind.Null, client.GetProperty("email").ValueKind);
        var appointment = Assert.Single((await (await provider.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync()).EnumerateArray());
        Assert.Equal("Mehmet Kaya", appointment.GetProperty("clientName").GetString());
        Assert.Equal("MEHMET  kaya", appointment.GetProperty("bookedName").GetString());
        Assert.Equal("mehmet@test.tr", appointment.GetProperty("bookedEmail").GetString());
        var fromDetail = Assert.Single((await (await provider.GetAsync($"/api/clients/{existingId}")).ReadJsonAsync())
            .GetProperty("appointments").EnumerateArray());
        Assert.Equal("BookingLink", fromDetail.GetProperty("source").GetString());
        Assert.Equal("MEHMET  kaya", fromDetail.GetProperty("bookedName").GetString());
    }

    [Fact]
    public async Task Book_SamePhoneDifferentName_CreatesSeparateClient()
    {
        var (provider, slug) = await SetupAsync();
        var existingId = (await (await provider.PostJsonAsync("/api/clients",
            new { fullName = "Mehmet Kaya", phone = "05334445566", email = "mehmet.eski@test.tr" })).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9, "05334445566", "Elif Kaya"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var clients = (await (await provider.GetAsync("/api/clients")).ReadJsonAsync()).EnumerateArray().ToList();
        Assert.Equal(2, clients.Count);
        var existing = clients.Single(c => c.GetProperty("id").GetString() == existingId);
        Assert.Equal("mehmet.eski@test.tr", existing.GetProperty("email").GetString());
        var elif = clients.Single(c => c.GetProperty("id").GetString() != existingId);
        Assert.Equal("Elif Kaya", elif.GetProperty("fullName").GetString());
        var appointment = Assert.Single((await (await provider.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync()).EnumerateArray());
        Assert.Equal(elif.GetProperty("id").GetString(), appointment.GetProperty("clientId").GetString());
    }

    [Fact]
    public async Task Book_WithoutEmail_Succeeds()
    {
        var (provider, slug) = await SetupAsync();

        var response = await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings",
            new { start = Dec2At9, fullName = "Mehmet Kaya", phone = "05334445566" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var appointment = Assert.Single((await (await provider.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync()).EnumerateArray());
        Assert.Equal(JsonValueKind.Null, appointment.GetProperty("bookedEmail").ValueKind);
    }

    [Fact]
    public async Task Book_SamePhoneOnOtherProvider_IsIsolated()
    {
        var (providerA, _) = await SetupAsync();
        var (providerB, slugB) = await SetupAsync();
        var aClientId = (await (await providerA.PostJsonAsync("/api/clients",
            new { fullName = "Mehmet Kaya", phone = "05334445566", email = "a@test.tr" })).ReadJsonAsync()).GetProperty("id").GetString();

        await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slugB}/bookings", Booking(Dec2At9));

        var aClients = (await (await providerA.GetAsync("/api/clients")).ReadJsonAsync()).EnumerateArray().ToList();
        var bClients = (await (await providerB.GetAsync("/api/clients")).ReadJsonAsync()).EnumerateArray().ToList();
        Assert.Equal(aClientId, Assert.Single(aClients).GetProperty("id").GetString());
        Assert.Equal("a@test.tr", aClients[0].GetProperty("email").GetString());
        Assert.NotEqual(aClientId, Assert.Single(bClients).GetProperty("id").GetString());
        Assert.Empty((await (await providerA.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync()).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await providerB.GetAsync($"/api/clients/{aClientId}")).StatusCode);
    }

    [Fact]
    public async Task Book_Invalid_Returns400()
    {
        var (_, slug) = await SetupAsync();

        var response = await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings",
            new { start = Dec2At9, fullName = "", phone = "1", email = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("phone", out _));
        Assert.True(errors.TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Book_TakenSlot_Returns409Turkish()
    {
        var (_, slug) = await SetupAsync();
        await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9));

        var response = await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9, "05321111111"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu saat az önce doldu, lütfen başka bir saat seçin.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task ConcurrentBookings_OnlyOneSucceeds()
    {
        var (provider, slug) = await SetupAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(i =>
            _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9, $"053200000{i:00}", $"K{i}"))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var list = await (await provider.GetAsync("/api/appointments?from=2026-12-02&to=2026-12-02")).ReadJsonAsync();
        Assert.Single(list.EnumerateArray());
    }

    [Fact]
    public async Task GetBooking_ReturnsInfo()
    {
        var (_, slug) = await SetupAsync();
        var token = await BookAndGetTokenAsync(slug);

        var body = await (await _factory.NewClient().GetAsync($"/api/public/bookings/{token}")).ReadJsonAsync();

        Assert.StartsWith("Test ", body.GetProperty("providerName").GetString());
        Assert.Equal(Dec2At9, body.GetProperty("start").GetString());
        Assert.Equal("Scheduled", body.GetProperty("status").GetString());
        Assert.True(body.GetProperty("canCancel").GetBoolean());
    }

    [Fact]
    public async Task ClientCancel_ReopensSlot()
    {
        var (_, slug) = await SetupAsync();
        var token = await BookAndGetTokenAsync(slug);

        var cancel = await _factory.NewClient().PostJsonAsync($"/api/public/bookings/{token}/cancel");
        var info = await (await _factory.NewClient().GetAsync($"/api/public/bookings/{token}")).ReadJsonAsync();

        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal("Cancelled", info.GetProperty("status").GetString());
        Assert.False(info.GetProperty("canCancel").GetBoolean());
        Assert.Contains(Dec2At9, (await Dec2StartsAsync(slug)).EnumerateArray().Select(s => s.GetString()));
    }

    [Fact]
    public async Task ClientCancel_Twice_Returns409()
    {
        var (_, slug) = await SetupAsync();
        var token = await BookAndGetTokenAsync(slug);
        await _factory.NewClient().PostJsonAsync($"/api/public/bookings/{token}/cancel");

        var again = await _factory.NewClient().PostJsonAsync($"/api/public/bookings/{token}/cancel");

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Bu randevu artık iptal edilemiyor.", (await again.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task UnknownCancelToken_Returns404()
    {
        var anonymous = _factory.NewClient();

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/public/bookings/tahmin-edilen-anahtar")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostJsonAsync("/api/public/bookings/tahmin-edilen-anahtar/cancel")).StatusCode);
    }

    [Fact]
    public async Task UnknownSlug_Returns404()
    {
        var anonymous = _factory.NewClient();

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/public/providers/olmayan-kisi")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync("/api/public/providers/olmayan-kisi/slots")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostJsonAsync("/api/public/providers/olmayan-kisi/bookings", Booking(Dec2At9))).StatusCode);
    }

    private async Task<string> BookAndGetTokenAsync(string slug)
    {
        var body = await (await _factory.NewClient().PostJsonAsync($"/api/public/providers/{slug}/bookings", Booking(Dec2At9))).ReadJsonAsync();
        return body.GetProperty("cancelUrl").GetString()!.Split('/').Last();
    }
}
