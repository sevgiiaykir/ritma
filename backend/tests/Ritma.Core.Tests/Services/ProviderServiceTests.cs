using Ritma.Core.Model;
using Ritma.Core.Services;

namespace Ritma.Core.Tests.Services;

public class ProviderServiceTests : ServiceTestBase
{
    [Fact]
    public async Task Register_CreatesProviderWithDefaults()
    {
        var provider = await RegisterAsync();

        Assert.Equal("ayse@test.tr", provider.Email);
        Assert.Equal("ayse-yilmaz", provider.Slug);
        Assert.Equal(50, provider.SessionLengthMinutes);
        Assert.NotEqual("parola123", provider.PasswordHash);
        Assert.Equal(Clock.GetUtcNow(), provider.CreatedAt);
    }

    [Fact]
    public async Task Register_RejectsShortPassword()
    {
        var result = await ProviderService.RegisterAsync("a@test.tr", "kisa", "Ayşe");

        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        Assert.Equal("Parola en az 8 karakter olmalı.", result.Error.Fields!["password"]);
    }

    [Theory]
    [InlineData("", "email")]
    [InlineData("gecersiz", "email")]
    public async Task Register_RejectsInvalidEmail(string email, string field)
    {
        var result = await ProviderService.RegisterAsync(email, "parola123", "Ayşe");

        Assert.Equal(ErrorKind.Validation, result.Error!.Kind);
        Assert.True(result.Error.Fields!.ContainsKey(field));
    }

    [Fact]
    public async Task Register_RejectsEmptyName()
    {
        var result = await ProviderService.RegisterAsync("a@test.tr", "parola123", "  ");

        Assert.True(result.Error!.Fields!.ContainsKey("displayName"));
    }

    [Fact]
    public async Task Register_RejectsDuplicateEmailCaseInsensitive()
    {
        await RegisterAsync("ayse@test.tr");

        var result = await ProviderService.RegisterAsync("AYSE@test.tr", "parola123", "Başka");

        Assert.Equal(ErrorKind.Conflict, result.Error!.Kind);
        Assert.Equal("Bu e-posta ile kayıtlı bir hesap var.", result.Error.Title);
    }

    [Fact]
    public async Task Register_GeneratesUniqueSlug()
    {
        var first = await RegisterAsync("a@test.tr", "Ayşe Yılmaz");
        var second = await RegisterAsync("b@test.tr", "Ayşe Yılmaz");

        Assert.Equal("ayse-yilmaz", first.Slug);
        Assert.Equal("ayse-yilmaz-2", second.Slug);
    }

    [Fact]
    public async Task Login_CorrectPassword_ReturnsProvider()
    {
        var provider = await RegisterAsync();

        var result = await ProviderService.LoginAsync("AYSE@test.tr", "parola123");

        Assert.Equal(provider.Id, result.Value!.Id);
    }

    [Theory]
    [InlineData("ayse@test.tr", "yanlis123")]
    [InlineData("yok@test.tr", "parola123")]
    public async Task Login_WrongCredentials_Unauthorized(string email, string password)
    {
        await RegisterAsync();

        var result = await ProviderService.LoginAsync(email, password);

        Assert.Equal(ErrorKind.Unauthorized, result.Error!.Kind);
        Assert.Equal("E-posta veya parola hatalı.", result.Error.Title);
    }

    [Fact]
    public async Task UpdateSettings_SavesValues()
    {
        var provider = await RegisterAsync();
        var hours = new WorkingHours(new Dictionary<DayOfWeek, TimeRange?>
        {
            [DayOfWeek.Saturday] = new(new TimeOnly(10, 0), new TimeOnly(14, 0)),
        });

        var result = await ProviderService.UpdateSettingsAsync(provider.Id, 30, hours);

        Assert.True(result.IsSuccess);
        var saved = await Providers.FindByIdAsync(provider.Id);
        Assert.Equal(30, saved!.SessionLengthMinutes);
        Assert.Null(saved.WorkingHours.For(DayOfWeek.Monday));
        Assert.Equal(new TimeOnly(10, 0), saved.WorkingHours.For(DayOfWeek.Saturday)!.Start);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(241)]
    public async Task UpdateSettings_RejectsSessionOutOfRange(int minutes)
    {
        var provider = await RegisterAsync();

        var result = await ProviderService.UpdateSettingsAsync(provider.Id, minutes, WorkingHours.Default);

        Assert.True(result.Error!.Fields!.ContainsKey("sessionLengthMinutes"));
    }

    [Fact]
    public async Task UpdateSettings_RejectsInvertedDay()
    {
        var provider = await RegisterAsync();
        var hours = new WorkingHours(new Dictionary<DayOfWeek, TimeRange?>
        {
            [DayOfWeek.Monday] = new(new TimeOnly(17, 0), new TimeOnly(9, 0)),
        });

        var result = await ProviderService.UpdateSettingsAsync(provider.Id, 50, hours);

        Assert.True(result.Error!.Fields!.ContainsKey("workingHours"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("parola123")]
    public async Task Login_AccountWithoutPassword_IsUnauthorized(string password)
    {
        await Providers.AddAsync(new Provider { Id = Guid.NewGuid(), Email = "google@test.tr", PasswordHash = null, GoogleSubject = "g-1" });

        var result = await ProviderService.LoginAsync("google@test.tr", password);

        Assert.Equal(ErrorKind.Unauthorized, result.Error?.Kind);
        Assert.Equal("E-posta veya parola hatalı.", result.Error?.Title);
    }
}
