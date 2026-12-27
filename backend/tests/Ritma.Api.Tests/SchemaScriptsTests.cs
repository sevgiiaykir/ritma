using System.Text.RegularExpressions;
using Ritma.Infrastructure.Postgres;

namespace Ritma.Api.Tests;

public class SchemaScriptsTests
{
    [Fact]
    public void Load_ReturnsInitialScriptFirst()
    {
        var first = SchemaScripts.Load()[0];

        Assert.Equal("001_initial", first.Id);
        Assert.Contains("CREATE TABLE providers", first.Sql);
    }

    [Fact]
    public void Load_IdsAreNumberedAndSorted()
    {
        var ids = SchemaScripts.Load().Select(s => s.Id).ToList();

        Assert.All(ids, id => Assert.Matches(new Regex(@"^\d{3}_[a-z0-9_]+$"), id));
        Assert.Equal(ids.OrderBy(id => id, StringComparer.Ordinal), ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Load_ReadsEveryScriptInDbMigrationsFolder()
    {
        var folder = Path.GetFullPath(Path.Combine(TestsDirectory(), "..", "..", "src", "db", "migrations"));
        var files = Directory.GetFiles(folder, "*.sql")
            .Select(f => (Id: Path.GetFileNameWithoutExtension(f), Sql: File.ReadAllText(f)))
            .OrderBy(f => f.Id, StringComparer.Ordinal)
            .ToList();

        var loaded = SchemaScripts.Load();

        Assert.Equal(files.Select(f => f.Id), loaded.Select(s => s.Id));
        Assert.Equal(files.Select(f => f.Sql), loaded.Select(s => s.Sql));
    }

    private static string TestsDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetDirectoryName(path)!;

    [Fact]
    public void ClientSearch_AddsFoldedNameColumn()
    {
        var sql = SchemaScripts.Load().Single(s => s.Id == "002_client_search").Sql;

        Assert.Contains("ADD COLUMN full_name_folded text NOT NULL", sql);
        Assert.Contains("DROP DEFAULT", sql);
    }

    [Fact]
    public void Initial_HasOverlapConstraint()
    {
        var sql = SchemaScripts.Load().Single(s => s.Id == "001_initial").Sql;

        Assert.Contains("EXCLUDE USING gist", sql);
        Assert.Contains("WHERE (status <> 'Cancelled')", sql);
    }

    [Fact]
    public void GoogleSignIn_ScriptKeepsPasswordAccounts()
    {
        var sql = SchemaScripts.Load().Single(s => s.Id == "004_google_sign_in").Sql;

        Assert.Contains("ALTER COLUMN password_hash DROP NOT NULL", sql);
        Assert.Contains("providers_google_subject_key", sql);
    }
}
