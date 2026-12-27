using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

public class GoogleSignInTests : ServiceTestBase
{
    private static GoogleIdentity Ayse(string subject = "g-1", string email = "ayse@test.tr", string name = "Ayşe Yılmaz") =>
        new(subject, email, name);

    [Fact]
    public async Task NewPerson_GetsAccountWithoutPassword()
    {
        var result = await ProviderService.SignInWithGoogleAsync(Ayse());

        Assert.True(result.IsSuccess, result.Error?.Title);
        Assert.False(result.Value!.PasswordRequired);
        var saved = (await Providers.FindByGoogleSubjectAsync("g-1"))!;
        Assert.Equal(result.Value.Provider.Id, saved.Id);
        Assert.Equal("Ayşe Yılmaz", saved.DisplayName);
        Assert.Equal("ayse@test.tr", saved.Email);
        Assert.Equal("ayse-yilmaz", saved.Slug);
        Assert.Null(saved.PasswordHash);
        Assert.Equal(Clock.GetUtcNow(), saved.CreatedAt);
    }

    [Fact]
    public async Task EmptyName_UsesEmailLocalPart()
    {
        var result = await ProviderService.SignInWithGoogleAsync(Ayse(name: " "));

        Assert.Equal("ayse", result.Value!.Provider.DisplayName);
    }

    [Fact]
    public async Task LinkedAccount_IsFoundBySubject_EvenIfEmailChanged()
    {
        var first = await ProviderService.SignInWithGoogleAsync(Ayse());

        var again = await ProviderService.SignInWithGoogleAsync(Ayse(email: "yeni@test.tr"));

        Assert.False(again.Value!.PasswordRequired);
        Assert.Equal(first.Value!.Provider.Id, again.Value.Provider.Id);
        Assert.Equal("ayse@test.tr", again.Value.Provider.Email);
        Assert.Null(await Providers.FindByEmailAsync("yeni@test.tr"));
    }

    [Fact]
    public async Task PasswordAccountWithSameEmail_RequiresPassword_AndIsNotLinked()
    {
        var existing = await RegisterAsync("ayse@test.tr");

        var result = await ProviderService.SignInWithGoogleAsync(Ayse(email: "AYSE@test.tr"));

        Assert.True(result.Value!.PasswordRequired);
        Assert.Equal(existing.Id, result.Value.Provider.Id);
        Assert.Null(existing.GoogleSubject);
        Assert.Null(await Providers.FindByGoogleSubjectAsync("g-1"));
    }

    [Fact]
    public async Task EmailOwnedByOtherGoogleAccount_IsConflict()
    {
        await ProviderService.SignInWithGoogleAsync(Ayse());

        var result = await ProviderService.SignInWithGoogleAsync(Ayse(subject: "g-2"));

        Assert.Equal(ErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Bu e-posta başka bir Google hesabına bağlı.", result.Error?.Title);
    }

    [Fact]
    public async Task Link_CorrectPassword_Links()
    {
        var existing = await RegisterAsync("ayse@test.tr");

        var link = await ProviderService.LinkGoogleAsync(existing.Id, "g-1", "parola123");

        Assert.True(link.IsSuccess, link.Error?.Title);
        var google = await ProviderService.SignInWithGoogleAsync(Ayse());
        Assert.False(google.Value!.PasswordRequired);
        Assert.Equal(existing.Id, google.Value.Provider.Id);
        Assert.True((await ProviderService.LoginAsync("ayse@test.tr", "parola123")).IsSuccess);
    }

    [Fact]
    public async Task Link_WrongPassword_IsUnauthorized_AndDoesNotLink()
    {
        var existing = await RegisterAsync("ayse@test.tr");

        var link = await ProviderService.LinkGoogleAsync(existing.Id, "g-1", "yanlis999");

        Assert.Equal(ErrorKind.Unauthorized, link.Error?.Kind);
        Assert.Equal("Parola hatalı.", link.Error?.Title);
        Assert.Null(existing.GoogleSubject);
    }

    [Fact]
    public async Task Link_AccountAlreadyLinkedToOtherSubject_IsConflict()
    {
        var existing = await RegisterAsync("ayse@test.tr");
        await ProviderService.LinkGoogleAsync(existing.Id, "g-1", "parola123");

        var link = await ProviderService.LinkGoogleAsync(existing.Id, "g-2", "parola123");

        Assert.Equal(ErrorKind.Conflict, link.Error?.Kind);
        Assert.Equal("g-1", existing.GoogleSubject);
    }

    [Fact]
    public async Task Link_SubjectUsedByOtherAccount_IsConflict()
    {
        await ProviderService.SignInWithGoogleAsync(Ayse(email: "baska@test.tr"));
        var existing = await RegisterAsync("ayse@test.tr");

        var link = await ProviderService.LinkGoogleAsync(existing.Id, "g-1", "parola123");

        Assert.Equal(ErrorKind.Conflict, link.Error?.Kind);
        Assert.Null(existing.GoogleSubject);
    }

    [Fact]
    public async Task ConcurrentFirstSignIns_CreateOneAccount()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => ProviderService.SignInWithGoogleAsync(Ayse()))));

        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error?.Title));
        Assert.Single(results.Select(r => r.Value!.Provider.Id).Distinct());
    }
}
