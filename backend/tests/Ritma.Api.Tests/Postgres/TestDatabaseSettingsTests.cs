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

    [Theory]
    // Aynı veritabanı, farklı kullanıcı: kullanıcı adı veritabanını belirlemez.
    [InlineData("Host=ep-dev-111.eu-central-1.aws.neon.tech;Database=ritma;Username=ritma_test;Password=gizli-test")]
    // Database yazılmamış: Npgsql kullanıcı adıyla aynı adlı veritabanına bağlanır.
    [InlineData("Host=ep-dev-111.eu-central-1.aws.neon.tech;Username=ritma;Password=gizli-test")]
    // Varsayılan port açıkça yazılmış.
    [InlineData("Host=ep-dev-111.eu-central-1.aws.neon.tech;Port=5432;Database=ritma;Username=baska")]
    public void SameDatabaseWrittenDifferently_Refuses(string testValue)
    {
        var settings = TestDatabaseSettings.Resolve(testValue, Dev);

        Assert.Null(settings.ConnectionString);
        Assert.NotNull(settings.Refusal);
    }

    [Theory]
    [InlineData("Host=127.0.0.1;Database=ritma;Username=test")]
    [InlineData("Host=::1;Database=ritma;Username=test")]
    [InlineData("Host=LOCALHOST;Database=ritma;Username=test")]
    public void LoopbackSpellings_AreTheSameServer(string testValue)
    {
        var settings = TestDatabaseSettings.Resolve(testValue, "Host=localhost;Database=ritma;Username=owner;Password=gizli-dev");

        Assert.Null(settings.ConnectionString);
        Assert.NotNull(settings.Refusal);
    }

    [Fact]
    public void AnyOfSeveralDevelopmentValues_Refuses()
    {
        var settings = TestDatabaseSettings.Resolve(Test, [null, Dev.Replace("ritma;", "baska;"), Test]);

        Assert.Null(settings.ConnectionString);
        Assert.NotNull(settings.Refusal);
    }

    [Fact]
    public void DevelopmentValues_AreAlsoReadFromTheApiFolder()
    {
        // API gizli değer dosyasını kendi klasöründen başlayarak arar; test de oradan aramalı.
        var root = Directory.CreateTempSubdirectory("ritma-devvalues-");
        try
        {
            var testsDir = Directory.CreateDirectory(Path.Combine(root.FullName, "tests", "Ritma.Api.Tests"));
            var apiDir = Directory.CreateDirectory(Path.Combine(root.FullName, "src", "Ritma.Api"));
            File.WriteAllText(Path.Combine(apiDir.FullName, ".env"), "ConnectionStrings__Ritma=" + Dev + Environment.NewLine);

            var values = TestDatabase.DevelopmentValues(_ => null, testsDir.FullName, apiDir.FullName);

            Assert.Equal([Dev], values);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void DevelopmentValues_IncludeTheEnvironmentVariable()
    {
        var empty = Directory.CreateTempSubdirectory("ritma-devvalues-");
        try
        {
            var values = TestDatabase.DevelopmentValues(
                key => key == "ConnectionStrings__Ritma" ? Dev : null, empty.FullName);

            Assert.Contains(Dev, values);
        }
        finally
        {
            empty.Delete(recursive: true);
        }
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
