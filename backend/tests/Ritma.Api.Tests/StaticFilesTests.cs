namespace Ritma.Api.Tests;

public class StaticFilesTests : IClassFixture<RitmaFactory>
{
    private readonly RitmaFactory _factory;

    public StaticFilesTests(RitmaFactory factory) => _factory = factory;

    [Fact]
    public async Task Root_ServesLandingPage()
    {
        var client = _factory.CreateClient();

        var page = await client.GetAsync("/");
        var html = await page.Content.ReadAsStringAsync();
        Assert.Equal(System.Net.HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("<h1 class=\"hero__title\">Ritma</h1>", html);

        var theme = await client.GetAsync("/shared/theme.css");
        Assert.Equal(System.Net.HttpStatusCode.OK, theme.StatusCode);
    }
}
