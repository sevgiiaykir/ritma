using Ritma.Core.Text;

namespace Ritma.Core.Tests;

public class TextFoldingTests
{
    [Theory]
    [InlineData("  ŞİRİN Çağlar ", "sirin caglar")]
    [InlineData("IŞIK", "isik")]
    [InlineData("Öğrenci Üye", "ogrenci uye")]
    [InlineData(null, "")]
    [InlineData("Ayşe   Nur\tYILMAZ", "ayse nur yilmaz")]
    [InlineData("Ali  Veli", "ali veli")]
    public void Fold_LowercasesAndStripsTurkishMarks(string? input, string expected)
    {
        Assert.Equal(expected, TextFolding.Fold(input));
    }
}

public class SlugGeneratorTests
{
    [Theory]
    [InlineData("Ayşe Yılmaz", "ayse-yilmaz")]
    [InlineData("  Dr. Öykü  Ünal! ", "dr-oyku-unal")]
    [InlineData("!!!", "danisman")]
    public void FromName_BuildsUrlSafeSlug(string name, string expected)
    {
        Assert.Equal(expected, SlugGenerator.FromName(name));
    }

    [Fact]
    public void MakeUnique_AppendsFirstFreeNumber()
    {
        Assert.Equal("ayse-3", SlugGenerator.MakeUnique("ayse", s => s is "ayse" or "ayse-2"));
        Assert.Equal("ali", SlugGenerator.MakeUnique("ali", _ => false));
    }
}
