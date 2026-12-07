namespace Ritma.Api.Tests.Postgres;

/// <summary>Veritabanına bağlanmadan, test veritabanı kararının kurallarını doğrular. Değerler sahte.</summary>
public class TestDatabaseSettingsTests
{
    private const string Dev = "Host=ep-dev-111.eu-central-1.aws.neon.tech;Database=ritma;Username=owner;Password=gizli-dev;SSL Mode=Require";
    private const string Test = "Host=ep-test-222.eu-central-1.aws.neon.tech;Database=ritma_test;Username=owner;Password=gizli-test;SSL Mode=Require";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    public void NoTestValue_SkipsEvenWhenDevelopmentValueExists(string? testValue)
    {
        var settings = TestDatabaseSettings.Resolve(testValue, Dev);

        Assert.Null(settings.ConnectionString);
        Assert.Equal("Test veritabanı değeri yok (ConnectionStrings__RitmaTest); PostgreSQL testleri atlandı.", settings.SkipReason);
        Assert.Null(settings.Refusal);
    }

    [Theory]
    [InlineData(Dev)]
    [InlineData("Host=EP-DEV-111.eu-central-1.aws.neon.tech;Database=ritma;Username=owner;Password=baska;SSL Mode=Require")]
    [InlineData("Host=ep-dev-111-pooler.eu-central-1.aws.neon.tech;Database=ritma;Username=owner;Password=gizli-dev")]
    [InlineData("Username=owner;Database=ritma;Host=ep-dev-111.eu-central-1.aws.neon.tech;Port=5432")]
    public void SameAsDevelopment_Refuses(string testValue)
    {
        var settings = TestDatabaseSettings.Resolve(testValue, Dev);

        Assert.Null(settings.ConnectionString);
        Assert.Null(settings.SkipReason);
        Assert.Equal("Test veritabanı geliştirme veritabanıyla aynı; PostgreSQL testleri çalıştırılmadı.", settings.Refusal);
    }

    [Fact]
    public void UnreadableTestValue_RefusesWithoutEchoingIt()
    {
        var settings = TestDatabaseSettings.Resolve("postgresql://owner:gizli@host/ritma_test", Dev);

        Assert.Null(settings.ConnectionString);
        Assert.Equal("Test veritabanı değeri okunamadı (Host=…;Database=… biçimi beklenir); PostgreSQL testleri çalıştırılmadı.", settings.Refusal);
    }

    [Theory]
    [InlineData(Dev)]
    [InlineData(null)]
    public void DifferentDatabase_IsUsed(string? developmentValue)
    {
        var settings = TestDatabaseSettings.Resolve(Test, developmentValue);

        Assert.Equal(Test, settings.ConnectionString);
        Assert.Null(settings.SkipReason);
        Assert.Null(settings.Refusal);
    }

    [Fact]
    public void SameHostDifferentDatabaseName_IsUsed()
    {
        var sameHost = "Host=ep-dev-111.eu-central-1.aws.neon.tech;Database=ritma_test;Username=owner;Password=gizli-dev";

        Assert.Equal(sameHost, TestDatabaseSettings.Resolve(sameHost, Dev).ConnectionString);
    }

    [Fact]
    public void Messages_NeverContainSecrets()
    {
        var all = new[]
        {
            TestDatabaseSettings.Resolve(null, Dev),
            TestDatabaseSettings.Resolve(Dev, Dev),
            TestDatabaseSettings.Resolve("postgresql://owner:gizli@host/ritma_test", Dev),
        };

        Assert.All(all, s => Assert.DoesNotContain("gizli", (s.SkipReason ?? "") + (s.Refusal ?? "")));
    }
}
