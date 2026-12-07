using System.Runtime.CompilerServices;
using Npgsql;
using Ritma.Api.Configuration;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// PostgreSQL testlerinin bağlandığı AYRI test veritabanı (ConnectionStrings__RitmaTest). Değer önce ortam
/// değişkeninden, yoksa gizli değer dosyasından okunur. Geliştirme değeri (ConnectionStrings__Ritma) yalnızca
/// karşılaştırma için okunur, hiçbir zaman bağlanmak için kullanılmaz. Hiçbir değer yazdırılmaz.
/// Ortam değişkeni "-" verilirse test veritabanı kapalıdır (dosyada değer olsa da).
/// </summary>
public static class TestDatabase
{
    private static readonly IReadOnlyDictionary<string, string> FileValues =
        DotEnvFile.Load(SourceDirectory(), Environment.GetEnvironmentVariable);

    private static readonly TestDatabaseSettings Settings = TestDatabaseSettings.Resolve(
        Read("ConnectionStrings__RitmaTest"), Read("ConnectionStrings__Ritma"));

    /// <summary>Değer yoksa testler atlanır. Değer geliştirme veritabanını gösteriyorsa atlanmaz, başarısız olur.</summary>
    public static string? SkipReason => Settings.SkipReason;

    /// <summary>Kullanılabilir test bağlantısı; yoksa ya da reddedildiyse nedeniyle fırlatır.</summary>
    public static string ConnectionString =>
        Settings.Require();

    /// <summary>Ritma tablolarını silip betikleri baştan çalıştırır ve test veritabanının veri kaynağını döner.</summary>
    public static async Task<NpgsqlDataSource> ResetAsync()
    {
        var dataSource = NpgsqlDataSource.Create(ConnectionString);
        await using (var drop = dataSource.CreateCommand(
            "DROP TABLE IF EXISTS appointments, clients, providers, schema_migrations CASCADE"))
        {
            await drop.ExecuteNonQueryAsync();
        }

        await SchemaMigrator.ApplyAsync(dataSource, SchemaScripts.Load());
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

    public static TestDatabaseSettings Resolve(string? testValue, string? developmentValue)
    {
        if (string.IsNullOrWhiteSpace(testValue) || testValue.Trim() == Disabled)
        {
            return new(null, "Test veritabanı değeri yok (ConnectionStrings__RitmaTest); PostgreSQL testleri atlandı.", null);
        }

        if (Target.TryRead(testValue) is not { } test)
        {
            return new(null, null, "Test veritabanı değeri okunamadı (Host=…;Database=… biçimi beklenir); PostgreSQL testleri çalıştırılmadı.");
        }

        var development = string.IsNullOrWhiteSpace(developmentValue) ? null : Target.TryRead(developmentValue);
        var same = development is null
            ? developmentValue is not null && string.Equals(testValue.Trim(), developmentValue.Trim(), StringComparison.Ordinal)
            : test == development;

        return same
            ? new(null, null, "Test veritabanı geliştirme veritabanıyla aynı; PostgreSQL testleri çalıştırılmadı.")
            : new(testValue, null, null);
    }

    /// <summary>Bir veritabanını belirleyen parçalar; parola ve diğer ayarlar karşılaştırmaya girmez.</summary>
    private sealed record Target(string Host, int Port, string? Database, string? Username)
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

                return new Target(NormalizeHost(b.Host), b.Port, b.Database, b.Username);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        // Neon'da aynı uç noktanın havuzlu adresi "-pooler" ekiyle gelir; aynı veritabanıdır.
        private static string NormalizeHost(string host)
        {
            var lower = host.Trim().ToLowerInvariant();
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
