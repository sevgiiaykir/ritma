namespace Ritma.Infrastructure.Postgres;

public sealed record SchemaScript(string Id, string Sql);

/// <summary>
/// backend/src/db/migrations altındaki numaralı SQL betikleri (gömülü kaynak). Çalışmış bir betik değiştirilmez;
/// değişiklik yeni numaralı betikle yapılır.
/// </summary>
public static class SchemaScripts
{
    private const string Prefix = "Migrations/";

    public static IReadOnlyList<SchemaScript> Load()
    {
        var assembly = typeof(SchemaScripts).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal) && name.EndsWith(".sql", StringComparison.Ordinal))
            .Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                return new SchemaScript(Path.GetFileNameWithoutExtension(name[Prefix.Length..]), reader.ReadToEnd());
            })
            .OrderBy(script => script.Id, StringComparer.Ordinal)
            .ToList();
    }
}
