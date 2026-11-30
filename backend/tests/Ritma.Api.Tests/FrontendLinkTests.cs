using System.Net;

namespace Ritma.Api.Tests;

/// <summary>Linkler isteğin Host değerinden değil, Frontend:BaseUrl ayarından üretilir.</summary>
public class FrontendLinkTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public FrontendLinkTests(RitmaFactory factory) => _factory = factory;

    [Fact]
    public async Task BookingUrl_UsesFrontendUrl()
    {
        var (provider, slug) = await SetupAsync();

        var get = await provider.GetAsync("/api/settings");
        var put = await provider.PutJsonAsync("/api/settings", new
        {
            sessionLengthMinutes = 30,
            workingHours = new { monday = new { start = "10:00", end = "14:00" } },
        });

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal($"https://frontend.test/r/{slug}", (await get.ReadJsonAsync()).GetProperty("bookingUrl").GetString());
        Assert.Equal($"https://frontend.test/r/{slug}", (await put.ReadJsonAsync()).GetProperty("bookingUrl").GetString());
    }

    [Fact]
    public async Task CancelUrl_UsesFrontendUrl()
    {
        var (_, slug) = await SetupAsync();
        var client = WithApiHost(_factory.NewClient());

        var response = await client.PostJsonAsync($"/api/public/providers/{slug}/bookings", new
        {
            start = "2026-12-02T09:00:00+03:00",
            fullName = "Mehmet Kaya",
            phone = "05334445566",
            email = "mehmet@test.tr",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(
            @"^https://frontend\.test/r/iptal/[A-Za-z0-9_-]{43}$",
            (await response.ReadJsonAsync()).GetProperty("cancelUrl").GetString());
    }

    private async Task<(HttpClient Provider, string Slug)> SetupAsync()
    {
        var provider = WithApiHost(await _factory.RegisterAsync($"{Guid.NewGuid():N}@test.tr", $"Link {Guid.NewGuid():N}"));
        var me = await (await provider.GetAsync("/api/auth/me")).ReadJsonAsync();
        return (provider, me.GetProperty("slug").GetString()!);
    }

    private static HttpClient WithApiHost(HttpClient client)
    {
        client.DefaultRequestHeaders.Host = "api.internal:5028";
        return client;
    }
}
