using Ritma.Core.Text;

namespace Ritma.Core.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("5321234567")]
    [InlineData("05321234567")]
    [InlineData("905321234567")]
    [InlineData("+90 532 123 45 67")]
    [InlineData("(0532) 123-4567")]
    public void TryNormalize_AcceptsTurkishMobileFormats(string input)
    {
        Assert.True(PhoneNumber.TryNormalize(input, out var normalized));
        Assert.Equal("+905321234567", normalized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("532123456")]
    [InlineData("04321234567")]
    [InlineData("123")]
    [InlineData("9053212345678")]
    public void TryNormalize_RejectsInvalid(string? input)
    {
        Assert.False(PhoneNumber.TryNormalize(input, out _));
    }

    [Fact]
    public void DigitsOnly_StripsEverythingButDigits()
    {
        Assert.Equal("905321234567", PhoneNumber.DigitsOnly("+90 (532) 123-45 67"));
        Assert.Equal("", PhoneNumber.DigitsOnly(null));
    }
}
