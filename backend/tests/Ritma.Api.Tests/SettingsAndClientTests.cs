using System.Net;
using System.Text.Json;

namespace Ritma.Api.Tests;

public class SettingsTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public SettingsTests(RitmaFactory factory) => _factory = factory;

    [Fact]
    public async Task Settings_DefaultsAndUpdate()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr", "Ayar Testi");

        var initial = await (await client.GetAsync("/api/settings")).ReadJsonAsync();

        Assert.Equal(50, initial.GetProperty("sessionLengthMinutes").GetInt32());
        var monday = initial.GetProperty("workingHours").GetProperty("monday");
        Assert.Equal("09:00", monday.GetProperty("start").GetString());
        Assert.Equal("17:00", monday.GetProperty("end").GetString());
        Assert.Equal(JsonValueKind.Null, initial.GetProperty("workingHours").GetProperty("saturday").ValueKind);
        Assert.EndsWith("/r/ayar-testi", initial.GetProperty("bookingUrl").GetString());

        var put = await client.PutJsonAsync("/api/settings", new
        {
            sessionLengthMinutes = 30,
            workingHours = new Dictionary<string, object?>
            {
                ["monday"] = null,
                ["saturday"] = new { start = "10:00", end = "14:00" },
            },
        });
        var updated = await (await client.GetAsync("/api/settings")).ReadJsonAsync();

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(30, updated.GetProperty("sessionLengthMinutes").GetInt32());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("workingHours").GetProperty("monday").ValueKind);
        Assert.Equal("10:00", updated.GetProperty("workingHours").GetProperty("saturday").GetProperty("start").GetString());
    }

    [Fact]
    public async Task Settings_InvalidSession_Returns400WithField()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var response = await client.PutJsonAsync("/api/settings", new { sessionLengthMinutes = 5, workingHours = new { } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("sessionLengthMinutes", out _));
    }

    [Fact]
    public async Task Settings_BadTimeFormat_Returns400()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var response = await client.PutJsonAsync("/api/settings", new
        {
            sessionLengthMinutes = 50,
            workingHours = new { monday = new { start = "9 sabah", end = "17:00" } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Settings_RequireAuth_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.NewClient().GetAsync("/api/settings")).StatusCode);
    }
}

public class ClientTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public ClientTests(RitmaFactory factory) => _factory = factory;

    private static object NewClientBody(string phone = "05321234567", string name = "Şule Çelik") =>
        new { fullName = name, birthDate = "1990-05-01", gender = "Female", phone, email = "sule@test.tr" };

    [Fact]
    public async Task Clients_CreateSearchGet()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var created = await client.PostJsonAsync("/api/clients", NewClientBody());
        var body = await created.ReadJsonAsync();
        var id = body.GetProperty("id").GetString();
        var search = await (await client.GetAsync("/api/clients?query=sule")).ReadJsonAsync();
        var detail = await (await client.GetAsync($"/api/clients/{id}")).ReadJsonAsync();

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("+905321234567", body.GetProperty("phone").GetString());
        Assert.Equal("1990-05-01", body.GetProperty("birthDate").GetString());
        Assert.Equal("Female", body.GetProperty("gender").GetString());
        Assert.False(body.GetProperty("sharesPhone").GetBoolean());
        Assert.Equal(1, search.GetArrayLength());
        Assert.Equal(id, detail.GetProperty("client").GetProperty("id").GetString());
        Assert.Equal(0, detail.GetProperty("appointments").GetArrayLength());
    }

    [Fact]
    public async Task Clients_Update()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");
        var id = (await (await client.PostJsonAsync("/api/clients", NewClientBody())).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await client.PutJsonAsync($"/api/clients/{id}", NewClientBody(name: "Şule Yeni"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Şule Yeni", (await response.ReadJsonAsync()).GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Clients_DuplicatePhoneAndName_Returns409WithExistingId()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");
        var id = (await (await client.PostJsonAsync("/api/clients", NewClientBody())).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await client.PostJsonAsync("/api/clients", NewClientBody(phone: "+90 532 123 45 67", name: " ŞULE  çelik "));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("Bu ad ve telefonla kayıtlı bir müşteri var.", body.GetProperty("title").GetString());
        Assert.Equal(id, body.GetProperty("detail").GetProperty("existingClientId").GetString());
    }

    [Fact]
    public async Task Clients_SamePhoneDifferentName_Created_WithSharesPhone()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");
        var firstId = (await (await client.PostJsonAsync("/api/clients", NewClientBody())).ReadJsonAsync()).GetProperty("id").GetString();

        var response = await client.PostJsonAsync("/api/clients", new { fullName = "Can Çelik", phone = "05321234567" });
        var body = await response.ReadJsonAsync();
        var first = await (await client.GetAsync($"/api/clients/{firstId}")).ReadJsonAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(body.GetProperty("sharesPhone").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("birthDate").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("gender").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("email").ValueKind);
        Assert.True(first.GetProperty("client").GetProperty("sharesPhone").GetBoolean());
        Assert.False(body.TryGetProperty("isIncomplete", out _));
    }

    [Fact]
    public async Task Clients_OnlyNameAndPhoneRequired()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var response = await client.PostJsonAsync("/api/clients", new { fullName = "", birthDate = "", gender = "", phone = "", email = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(["fullName", "phone"], errors.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Fact]
    public async Task Clients_InvalidPhone_Returns400Turkish()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var response = await client.PostJsonAsync("/api/clients", NewClientBody(phone: "123"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Geçerli bir cep telefonu numarası girin.", (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("phone").GetString());
    }

    [Fact]
    public async Task Clients_InvalidGenderOrDate_Returns400NotServerError()
    {
        var client = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");

        var badGender = await client.PostJsonAsync("/api/clients", new { fullName = "A", birthDate = "1990-01-01", gender = "Bilinmez", phone = "05321234567" });
        var badDate = await client.PostJsonAsync("/api/clients", new { fullName = "A", birthDate = "31.12.1990", gender = "Male", phone = "05321234567" });

        Assert.Equal(HttpStatusCode.BadRequest, badGender.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badDate.StatusCode);
    }

    [Fact]
    public async Task OtherProvidersClient_Returns404()
    {
        var owner = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr");
        var intruder = await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr", "Başka");
        var id = (await (await owner.PostJsonAsync("/api/clients", NewClientBody())).ReadJsonAsync()).GetProperty("id").GetString();

        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/clients/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.PutJsonAsync($"/api/clients/{id}", NewClientBody())).StatusCode);
        Assert.Equal(0, (await (await intruder.GetAsync("/api/clients")).ReadJsonAsync()).GetArrayLength());
    }

    [Fact]
    public async Task Clients_RequireAuth_401()
    {
        var anonymous = _factory.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostJsonAsync("/api/clients", NewClientBody())).StatusCode);
    }
}
