namespace NetSwitch.Shell.Tests;

public class PowerShellEscapeTests
{
    [Theory]
    [InlineData("Ethernet", "'Ethernet'")]
    [InlineData("Ethernet 2", "'Ethernet 2'")]
    [InlineData("", "''")]
    [InlineData("Kantor's LAN", "'Kantor''s LAN'")]
    [InlineData("$env:USERNAME", "'$env:USERNAME'")]           // no variable expansion inside '...'
    [InlineData("a\u2019b", "'a\u2019\u2019b'")]               // smart quote ’ is doubled too
    public void Quote_ProducesSingleQuotedLiteral(string value, string expected)
    {
        Assert.Equal(expected, PowerShellEscape.Quote(value));
    }

    [Fact]
    public void Quote_InjectionAttempt_StaysInsideTheString()
    {
        string quoted = PowerShellEscape.Quote("x'; Remove-Item C:\\ -Recurse; '");

        Assert.Equal("'x''; Remove-Item C:\\ -Recurse; '''", quoted);
    }
}
