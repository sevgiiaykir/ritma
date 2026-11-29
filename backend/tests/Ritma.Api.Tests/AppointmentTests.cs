using System.Net;
using System.Text.Json;

namespace Ritma.Api.Tests;

public class AppointmentTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public AppointmentTests(RitmaFactory factory) => _factory = factory;

    // RitmaFactory saati: 2026-12-01 09:00 +03:00 (Salı)

    private async Task<(HttpClient Http, string ClientId)> SetupAsync(string phone = "05321234567")
    {
        var http = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");
        var created = await http.PostJsonAsync("/api/clients",
            new { fullName = "Şule Çelik", birthDate = "1990-05-01", gender = "Female", phone });
        return (http, (await created.ReadJsonAsync()).GetProperty("id").GetString()!);
    }

    private static Task<HttpResponseMessage> CreateAsync(HttpClient http, string clientId, string start, string end) =>
        http.PostJsonAsync("/api/appointments", new { clientId, start, end });

    private static async Task<JsonElement> ListAsync(HttpClient http, string from, string to) =>
        await (await http.GetAsync($"/api/appointments?from={from}&to={to}")).ReadJsonAsync();

    [Fact]
    public async Task Create_ThenListToday()
    {
        var (http, clientId) = await SetupAsync();

        var created = await CreateAsync(http, clientId, "2026-12-01T10:00:00+03:00", "2026-12-01T10:50:00+03:00");
        var list = await ListAsync(http, "2026-12-01", "2026-12-01");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = Assert.Single(list.EnumerateArray());
        Assert.Equal("Şule Çelik", item.GetProperty("clientName").GetString());
        Assert.Equal(clientId, item.GetProperty("clientId").GetString());
        Assert.Equal("2026-12-01T10:00:00+03:00", item.GetProperty("start").GetString());
        Assert.Equal("Scheduled", item.GetProperty("status").GetString());
        Assert.Equal("Panel", item.GetProperty("source").GetString());
    }

    [Fact]
    public async Task Create_Overlap_Returns409WithConflictDetail()
    {
        var (http, clientId) = await SetupAsync();
        await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00");

        var response = await CreateAsync(http, clientId, "2026-12-02T10:30:00+03:00", "2026-12-02T11:30:00+03:00");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("Bu saatte başka bir randevu var.", body.GetProperty("title").GetString());
        Assert.Equal("Şule Çelik", body.GetProperty("detail").GetProperty("clientName").GetString());
        Assert.Equal("2026-12-02T10:00:00+03:00", body.GetProperty("detail").GetProperty("start").GetString());
    }

    [Theory]
    [InlineData("2026-12-02T11:00:00+03:00", "2026-12-02T10:00:00+03:00")]
    [InlineData("yarın", "2026-12-02T10:00:00+03:00")]
    [InlineData("2026-12-02T10:00:00", "2026-12-02T11:00:00")]
    public async Task InvalidRange_Returns400(string start, string end)
    {
        var (http, clientId) = await SetupAsync();

        var response = await CreateAsync(http, clientId, start, end);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(JsonValueKind.Object, (await response.ReadJsonAsync()).GetProperty("errors").ValueKind);
    }

    [Fact]
    public async Task List_MissingOrBadDates_Returns400()
    {
        var (http, _) = await SetupAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/appointments")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/appointments?from=2026-12-01&to=dun")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/api/appointments?from=2026-12-05&to=2026-12-01")).StatusCode);
    }

    [Fact]
    public async Task Update_MovesAppointment()
    {
        var (http, clientId) = await SetupAsync();
        var id = (await (await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await http.PutJsonAsync($"/api/appointments/{id}",
            new { clientId, start = "2026-12-03T14:00:00+03:00", end = "2026-12-03T14:45:00+03:00" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single((await ListAsync(http, "2026-12-03", "2026-12-03")).EnumerateArray());
    }

    [Fact]
    public async Task Update_Cancelled_Returns409()
    {
        var (http, clientId) = await SetupAsync();
        var id = (await (await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();
        await http.PostJsonAsync($"/api/appointments/{id}/status", new { status = "Cancelled" });

        var response = await http.PutJsonAsync($"/api/appointments/{id}",
            new { clientId, start = "2026-12-03T10:00:00+03:00", end = "2026-12-03T11:00:00+03:00" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Bu randevu artık düzenlenemiyor.", (await response.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Status_AttendedFuture_Returns409()
    {
        var (http, clientId) = await SetupAsync();
        var id = (await (await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await http.PostJsonAsync($"/api/appointments/{id}/status", new { status = "Attended" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Status_UnknownValue_Returns400()
    {
        var (http, clientId) = await SetupAsync();
        var id = (await (await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await http.PostJsonAsync($"/api/appointments/{id}/status", new { status = "Bitti" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Status_CancelFreesTime()
    {
        var (http, clientId) = await SetupAsync();
        var id = (await (await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();

        var cancel = await http.PostJsonAsync($"/api/appointments/{id}/status", new { status = "Cancelled" });
        var again = await CreateAsync(http, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00");

        Assert.Equal("Cancelled", (await cancel.ReadJsonAsync()).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task OtherProvidersAppointment_Returns404()
    {
        var (owner, clientId) = await SetupAsync();
        var (intruder, intruderClientId) = await SetupAsync();
        var id = (await (await CreateAsync(owner, clientId, "2026-12-02T10:00:00+03:00", "2026-12-02T11:00:00+03:00")).ReadJsonAsync()).GetProperty("id").GetString();

        Assert.Equal(0, (await ListAsync(intruder, "2026-12-02", "2026-12-02")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PutJsonAsync($"/api/appointments/{id}",
            new { clientId = intruderClientId, start = "2026-12-03T10:00:00+03:00", end = "2026-12-03T11:00:00+03:00" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PostJsonAsync($"/api/appointments/{id}/status", new { status = "Cancelled" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CreateAsync(intruder, clientId, "2026-12-04T10:00:00+03:00", "2026-12-04T11:00:00+03:00")).StatusCode);
    }

    [Fact]
    public async Task Today_UsesIstanbulDate()
    {
        var (http, clientId) = await SetupAsync();
        await CreateAsync(http, clientId, "2026-12-01T00:30:00+03:00", "2026-12-01T01:00:00+03:00");

        var list = await ListAsync(http, "2026-12-01", "2026-12-01");
        var previous = await ListAsync(http, "2026-11-30", "2026-11-30");

        Assert.Single(list.EnumerateArray());
        Assert.Equal(0, previous.GetArrayLength());
    }

    [Fact]
    public async Task Appointments_RequireAuth_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _factory.NewClient().GetAsync("/api/appointments?from=2026-12-01&to=2026-12-01")).StatusCode);
    }
}
