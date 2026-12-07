using System.Runtime.CompilerServices;
using Npgsql;
using Ritma.Api.Configuration;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests.Postgres;

/// <summary>
/// PostgreSQL depo testlerinin bağlandığı AYRI test veritabanı (ConnectionStrings__RitmaTest).
/// Değer önce ortam değişkeninden, yoksa gizli değer dosyasından okunur; hiçbir değer yazdırılmaz.
/// </summary>
public static class TestDatabase
{
    private const string TestKey = "ConnectionStrings__RitmaTest";
    private const string DevelopmentKey = "ConnectionStrings__Ritma";

    private static readonly IReadOnlyDictionary<string, string> FileValues =
        DotEnvFile.Load(SourceDirectory(), Environment.GetEnvironmentVariable);

    public static string? ConnectionString { get; } = Read(TestKey);

    public static string? SkipReason { get; } = string.IsNullOrWhiteSpace(ConnectionString)
        ? "Test veritabanı değeri yok (ConnectionStrings__RitmaTest); PostgreSQL testleri atlandı."
        : null;

    /// <summary>Ritma tablolarını silip betikleri baştan çalıştırır ve test veritabanının veri kaynağını döner.</summary>
    public static async Task<NpgsqlDataSource> ResetAsync()
    {
        if (ConnectionString is null)
        {
            throw new InvalidOperationException(SkipReason);
        }

        if (IsSameDatabase(ConnectionString, Read(DevelopmentKey)))
        {
            throw new InvalidOperationException("Test veritabanı geliştirme veritabanıyla aynı; testler çalıştırılmadı.");
        }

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
        if (string.IsNullOrWhiteSpace(value))
        {
            value = FileValues.GetValueOrDefault(key.Replace("__", ":"));
        }

        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static bool IsSameDatabase(string test, string? development)
    {
        if (development is null)
        {
            return false;
        }

        try
        {
            var a = new NpgsqlConnectionStringBuilder(test);
            var b = new NpgsqlConnectionStringBuilder(development);
            return string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase)
                && string.Equals(a.Database, b.Database, StringComparison.Ordinal)
                && string.Equals(a.Username, b.Username, StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            // Biçimi çözülemeyen değerlerde metin karşılaştırmasıyla yetinilir; yine de aynıysa çalıştırılmaz.
            return string.Equals(test.Trim(), development.Trim(), StringComparison.Ordinal);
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
