using System.Net;
using System.Runtime.CompilerServices;
using Npgsql;
using Ritma.Api.Configuration;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// PostgreSQL testlerinin bağlandığı AYRI test veritabanı (ConnectionStrings__RitmaTest). Değer önce ortam
/// değişkeninden, yoksa gizli değer dosyasından okunur. Geliştirme değeri (ConnectionStrings__Ritma) yalnızca
/// karşılaştırma için okunur, hiçbir zaman bağlanmak için kullanılmaz: ortam değişkeninden ve gizli değer
/// dosyasının hem test klasöründen hem API klasöründen (API'nin aradığı yerden) bulunan kopyalarından.
/// Hiçbir değer yazdırılmaz. Ortam değişkeni "-" verilirse test veritabanı kapalıdır (dosyada değer olsa da).
/// Tablolar yalnızca bir kişinin elle işaretlediği veritabanında silinir (<see cref="MarkerTable"/>).
/// </summary>
public static class TestDatabase
{
    /// <summary>Test veritabanına bir kez elle eklenir; testler bu tabloyu hiçbir zaman oluşturmaz ya da silmez.</summary>
    public const string MarkerTable = "ritma_test_database_marker";

    private const string DevelopmentKey = "ConnectionStrings__Ritma";

    private static readonly string TestsDirectory = SourceDirectory();

    // Ritma.Api.Tests/Postgres → backend/src/Ritma.Api (API gizli değer dosyasını buradan başlayarak arar).
    private static readonly string ApiDirectory =
        Path.GetFullPath(Path.Combine(TestsDirectory, "..", "..", "..", "src", "Ritma.Api"));

    private static readonly IReadOnlyDictionary<string, string> FileValues =
        DotEnvFile.Load(TestsDirectory, Environment.GetEnvironmentVariable);

    private static readonly TestDatabaseSettings Settings = TestDatabaseSettings.Resolve(
        Read("ConnectionStrings__RitmaTest"),
        [.. DevelopmentValues(Environment.GetEnvironmentVariable, TestsDirectory, ApiDirectory)]);

    /// <summary>Değer yoksa testler atlanır. Değer geliştirme veritabanını gösteriyorsa atlanmaz, başarısız olur.</summary>
    public static string? SkipReason => Settings.SkipReason;

    /// <summary>Kullanılabilir test bağlantısı; yoksa ya da reddedildiyse nedeniyle fırlatır.</summary>
    public static string ConnectionString =>
        Settings.Require();

    /// <summary>Geliştirme değerinin bulunabileceği her kopya (ortam değişkeni ve her klasörden bulunan dosya).</summary>
    public static IReadOnlyList<string> DevelopmentValues(Func<string, string?> getEnvironmentVariable, params string[] startDirectories)
    {
        var values = new List<string?> { getEnvironmentVariable(DevelopmentKey) };
        values.AddRange(startDirectories.Select(dir =>
            DotEnvFile.Load(dir, _ => null).GetValueOrDefault(DevelopmentKey.Replace("__", ":"))));
        return values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// İşaretli test veritabanında Ritma tablolarını silip betikleri baştan çalıştırır ve veri kaynağını döner.
    /// İşaret yoksa hiçbir şey silmeden durur.
    /// </summary>
    public static Task<NpgsqlDataSource> ResetAsync() => ResetAsync(ConnectionString);

    /// <summary>
    /// <see cref="ResetAsync()"/>; işaret kontrolünü test etmek için bağlantı değeri alır. <paramref name="lastScript"/>
    /// verilirse yalnızca o betiğe kadar (dahil) kurar: yeni bir betiğin eski verilerle çalışmasını denemek için.
    /// </summary>
    public static async Task<NpgsqlDataSource> ResetAsync(string connectionString, string? lastScript = null)
    {
        var dataSource = NpgsqlDataSource.Create(connectionString);
        await using (var marker = dataSource.CreateCommand($"SELECT to_regclass('public.{MarkerTable}') IS NOT NULL"))
        {
            if (await marker.ExecuteScalarAsync() is not true)
            {
                await dataSource.DisposeAsync();
                throw new TestDatabaseRefusedException(
                    $"Test veritabanı işaretli değil; hiçbir tablo silinmedi. Bu gerçekten TEST veritabanıysa Neon'da bir kez şunu çalıştırın: CREATE TABLE {MarkerTable} ();");
            }
        }

        await using (var drop = dataSource.CreateCommand(
            "DROP TABLE IF EXISTS appointments, clients, providers, schema_migrations CASCADE"))
        {
            await drop.ExecuteNonQueryAsync();
        }

        var scripts = SchemaScripts.Load()
            .Where(s => lastScript is null || string.CompareOrdinal(s.Id, lastScript) <= 0)
            .ToList();
        await SchemaMigrator.ApplyAsync(dataSource, scripts);
        return dataSource;
    }

    // Testler başka bir çıktı klasöründe derlenebilir; arama bu kaynak dosyanın klasöründen başlar.
    private static string SourceDirectory([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static string? Read(string key)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrWhiteSpace(value) ? FileValues.GetValueOrDefault(key.Replace("__", ":")) : value;
    }
}

/// <summary>Test veritabanı kararı: kullan, atla ya da reddet. Mesajlar hiçbir değeri içermez.</summary>
public sealed record TestDatabaseSettings(string? ConnectionString, string? SkipReason, string? Refusal)
{
    public const string Disabled = "-";

    /// <summary>Kullanılabilir bağlantıyı döner; yoksa ya da reddedildiyse nedeniyle fırlatır (bağlanmaz).</summary>
    public string Require() =>
        ConnectionString ?? throw new InvalidOperationException(Refusal ?? SkipReason);

    /// <summary>
    /// Geliştirme değerlerinden (birden çok kaynak olabilir) herhangi biri aynı veritabanını gösteriyorsa reddeder.
    /// </summary>
    public static TestDatabaseSettings Resolve(string? testValue, params string?[] developmentValues)
    {
        if (string.IsNullOrWhiteSpace(testValue) || testValue.Trim() == Disabled)
        {
            return new(null, "Test veritabanı değeri yok (ConnectionStrings__RitmaTest); PostgreSQL testleri atlandı.", null);
        }

        if (Target.TryRead(testValue) is not { } test)
        {
            return new(null, null, "Test veritabanı değeri okunamadı (Host=…;Database=… biçimi beklenir); PostgreSQL testleri çalıştırılmadı.");
        }

        var same = (developmentValues ?? [])
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Any(v => Target.TryRead(v!) is { } development
                ? test == development
                : string.Equals(testValue.Trim(), v!.Trim(), StringComparison.Ordinal));

        return same
            ? new(null, null, "Test veritabanı geliştirme veritabanıyla aynı; PostgreSQL testleri çalıştırılmadı.")
            : new(testValue, null, null);
    }

    /// <summary>
    /// Bir veritabanını belirleyen parçalar: sunucu, port ve bağlanılan veritabanı. Kullanıcı adı veritabanını
    /// belirlemez (aynı veritabanına farklı kullanıcıyla bağlanılabilir); yalnızca Database yazılmamışsa
    /// Npgsql'in yaptığı gibi veritabanı adı yerine geçer.
    /// </summary>
    private sealed record Target(string Host, int Port, string? Database)
    {
        public static Target? TryRead(string value)
        {
            try
            {
                var b = new NpgsqlConnectionStringBuilder(value);
                if (string.IsNullOrWhiteSpace(b.Host))
                {
                    return null;
                }

                var database = string.IsNullOrWhiteSpace(b.Database) ? b.Username : b.Database;
                return new Target(NormalizeHost(b.Host), b.Port, database?.Trim().ToLowerInvariant());
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // Aynı bilgisayarın farklı yazımları aynı sunucudur. Neon'da aynı uç noktanın havuzlu adresi
        // "-pooler" ekiyle gelir; o da aynı veritabanıdır.
        private static string NormalizeHost(string host)
        {
            var lower = host.Trim().ToLowerInvariant();
            if (lower is "localhost" or "::1" or "[::1]" || (IPAddress.TryParse(lower, out var ip) && IPAddress.IsLoopback(ip)))
            {
                return "localhost";
            }

            var dot = lower.IndexOf('.');
            var first = dot < 0 ? lower : lower[..dot];
            return first.EndsWith("-pooler", StringComparison.Ordinal)
                ? first[..^"-pooler".Length] + (dot < 0 ? "" : lower[dot..])
                : lower;
        }
    }
}

/// <summary>Test veritabanı değeri yoksa testi "atlandı" olarak gösterir.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        Skip = TestDatabase.SkipReason;
    }
}

/// <summary>Bütün PostgreSQL testleri aynı veritabanını kullandığı için sırayla çalışır.</summary>
[CollectionDefinition("Postgres", DisableParallelization = true)]
public sealed class PostgresCollection;

/// <summary>Test sunucusu güvenlik kuralı yüzünden başlatılmadı (veritabanı seçimi onaylı değil).</summary>
public sealed class TestDatabaseRefusedException(string message) : InvalidOperationException(message);
