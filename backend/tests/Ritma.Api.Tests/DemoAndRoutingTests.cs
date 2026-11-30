using System.Net;

namespace Ritma.Api.Tests;

public class DevelopmentFactory : RitmaFactory
{
    protected override string Environment => "Development";
}

public class DemoSeedTests : IClassFixture<DevelopmentFactory>
{
    private readonly DevelopmentFactory _factory;

    public DemoSeedTests(DevelopmentFactory factory) => _factory = factory;

    [Fact]
    public async Task Seed_InDevelopment_DemoLoginWorks_TodayHas3Plus()
    {
        var http = _factory.NewClient();

        var login = await http.PostJsonAsync("/api/auth/login", new { email = "demo@ritma.local", password = "demo1234" });
        var today = await (await http.GetAsync("/api/appointments?from=2026-12-01&to=2026-12-01")).ReadJsonAsync();
        var clients = await (await http.GetAsync("/api/clients")).ReadJsonAsync();
        var range = await (await http.GetAsync("/api/appointments?from=2026-11-28&to=2026-12-14")).ReadJsonAsync();
        var statuses = range.EnumerateArray().Select(a => a.GetProperty("status").GetString()).ToList();

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("Demo Danışman", (await login.ReadJsonAsync()).GetProperty("displayName").GetString());
        Assert.True(today.GetArrayLength() >= 3);
        Assert.Equal(8, clients.GetArrayLength());
        Assert.InRange(range.GetArrayLength(), 13, 17);
        Assert.Contains("Attended", statuses);
        Assert.Contains("NoShow", statuses);
        Assert.Single(statuses, s => s == "Cancelled");
    }
}

public class RoutingTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public RoutingTests(RitmaFactory factory) => _factory = factory;

    [Fact]
    public async Task Seed_NotInTesting()
    {
        var login = await _factory.NewClient().PostJsonAsync("/api/auth/login", new { email = "demo@ritma.local", password = "demo1234" });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task AppRoute_ServesPanel()
    {
        var response = await _factory.NewClient().GetAsync("/app/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-page=\"panel\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task BookingRoute_ServesBookingPage()
    {
        var response = await _factory.NewClient().GetAsync("/r/ayse-yilmaz");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("data-page=\"booking\"", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CancelRoute_ServesCancelPage()
    {
        var response = await _factory.NewClient().GetAsync("/r/iptal/abc123");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("data-page=\"cancel\"", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/r/booking.js", "text/javascript")]
    [InlineData("/css/booking.css", "text/css")]
    public async Task BookingAssets_ServedAsStaticFiles(string path, string mediaType)
    {
        var response = await _factory.NewClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task UnknownApi_Returns404Json()
    {
        var response = await _factory.NewClient().GetAsync("/api/yok");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
