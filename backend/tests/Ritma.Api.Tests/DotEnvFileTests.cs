using System.Text;
using Ritma.Api.Configuration;

namespace Ritma.Api.Tests;

public class DotEnvFileTests
{
    private const string FileName = ".env";

    [Fact]
    public void Parse_SkipsBlankAndCommentLines()
    {
        var values = DotEnvFile.Parse(["", "  ", "# yorum", "A=1"]);

        Assert.Equal(new Dictionary<string, string> { ["A"] = "1" }, values);
    }

    [Fact]
    public void Parse_ValueWithEqualsAndSemicolons_KeepsWholeValue()
    {
        var values = DotEnvFile.Parse(["ConnectionStrings__Ritma=Host=h;Password=p=q;SSL Mode=Require"]);

        Assert.Equal("Host=h;Password=p=q;SSL Mode=Require", values["ConnectionStrings__Ritma"]);
    }

    [Fact]
    public void Parse_TrimsAndStripsMatchingQuotes()
    {
        var values = DotEnvFile.Parse([" A = \"x y\" ", "B='z'", "C=\"q"]);

        Assert.Equal("x y", values["A"]);
        Assert.Equal("z", values["B"]);
        Assert.Equal("\"q", values["C"]);
    }

    [Theory]
    [InlineData("A=1", "gizli-satir", "2. satır")]
    [InlineData("=gizli-deger", null, "1. satır")]
    public void Parse_InvalidLine_ThrowsWithLineNumberOnly(string first, string? second, string expected)
    {
        var lines = second is null ? new[] { first } : new[] { first, second };

        var error = Assert.Throws<InvalidOperationException>(() => DotEnvFile.Parse(lines));

        Assert.Contains(expected, error.Message);
        Assert.DoesNotContain("gizli", error.Message);
    }

    [Fact]
    public void Find_ReturnsNearestUpward()
    {
        WithTempDir(root =>
        {
            var a = Directory.CreateDirectory(Path.Combine(root, "a")).FullName;
            var b = Directory.CreateDirectory(Path.Combine(a, "b")).FullName;
            File.WriteAllText(Path.Combine(root, FileName), "X=1");
            File.WriteAllText(Path.Combine(a, FileName), "X=2");

            Assert.Equal(Path.Combine(a, FileName), DotEnvFile.Find(b));
        });
    }

    [Fact]
    public void Find_NoFileInTempTree_ReturnsNullOrOutside()
    {
        WithTempDir(root =>
        {
            var found = DotEnvFile.Find(Directory.CreateDirectory(Path.Combine(root, "a")).FullName);

            Assert.True(found is null || !found.StartsWith(root, StringComparison.OrdinalIgnoreCase));
        });
    }

    [Fact]
    public void Load_EnvironmentVariableWins()
    {
        WithTempDir(root =>
        {
            File.WriteAllText(Path.Combine(root, FileName), "A__B=dosya\nC=1");

            var values = DotEnvFile.Load(root, name => name == "A__B" ? "ortam" : null);

            Assert.False(values.ContainsKey("A:B"));
            Assert.Equal("1", values["C"]);
        });
    }

    [Fact]
    public void Load_MapsDoubleUnderscoreToColon()
    {
        WithTempDir(root =>
        {
            File.WriteAllText(Path.Combine(root, FileName), "ConnectionStrings__Ritma=x");

            var values = DotEnvFile.Load(root, _ => null);

            Assert.Equal("x", values["ConnectionStrings:Ritma"]);
        });
    }

    [Fact]
    public void Load_FileWithBomAndCrlf_ReadsKey()
    {
        WithTempDir(root =>
        {
            File.WriteAllText(Path.Combine(root, FileName), "ConnectionStrings__Ritma=x\r\nB=y\r\n", new UTF8Encoding(true));

            var values = DotEnvFile.Load(root, _ => null);

            Assert.Equal("x", values["ConnectionStrings:Ritma"]);
            Assert.Equal("y", values["B"]);
        });
    }

    private static void WithTempDir(Action<string> test)
    {
        var dir = Directory.CreateTempSubdirectory("ritma-dotenv-").FullName;
        try
        {
            test(dir);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
