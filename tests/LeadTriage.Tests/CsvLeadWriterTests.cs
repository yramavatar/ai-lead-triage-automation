using LeadTriage.Output;

namespace LeadTriage.Tests;

public class CsvLeadWriterTests
{
    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a, b", "\"a, b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("line1\nline2", "\"line1\nline2\"")]
    [InlineData("=HYPERLINK(\"x\")", "\"'=HYPERLINK(\"\"x\"\")\"")]
    [InlineData("+91 98765 43210", "+91 98765 43210")]
    public void Escapes_values_safely(string input, string expected)
    {
        Assert.Equal(expected, CsvLeadWriter.Escape(input));
    }
}
