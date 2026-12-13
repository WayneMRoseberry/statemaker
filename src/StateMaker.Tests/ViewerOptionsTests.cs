using StateMaker.Viewer;

namespace StateMaker.Tests;

public class ViewerOptionsTests
{
    [Fact]
    public void TryParse_NoArguments_UsesDefaults()
    {
        bool ok = ViewerOptions.TryParse(Array.Empty<string>(), out var options, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Null(options.ModelFilePath);
        Assert.Equal(ViewerOptions.DefaultPort, options.Port);
        Assert.Equal(5000, options.Port);
        Assert.False(options.NoBrowser);
    }

    [Fact]
    public void TryParse_FileOnly_SetsModelFilePath()
    {
        bool ok = ViewerOptions.TryParse(new[] { "machine.json" }, out var options, out _);

        Assert.True(ok);
        Assert.Equal("machine.json", options.ModelFilePath);
        Assert.Equal(5000, options.Port);
    }

    [Fact]
    public void TryParse_FileWithPort_SetsBoth()
    {
        bool ok = ViewerOptions.TryParse(new[] { "machine.json", "--port", "8080" }, out var options, out _);

        Assert.True(ok);
        Assert.Equal("machine.json", options.ModelFilePath);
        Assert.Equal(8080, options.Port);
    }

    [Fact]
    public void TryParse_PortBeforeFile_SetsBoth()
    {
        bool ok = ViewerOptions.TryParse(new[] { "--port", "1", "machine.json" }, out var options, out _);

        Assert.True(ok);
        Assert.Equal("machine.json", options.ModelFilePath);
        Assert.Equal(1, options.Port);
    }

    [Fact]
    public void TryParse_MaxPort_Accepted()
    {
        bool ok = ViewerOptions.TryParse(new[] { "--port", "65535" }, out var options, out _);

        Assert.True(ok);
        Assert.Equal(65535, options.Port);
    }

    [Fact]
    public void TryParse_NoBrowser_SetsFlag()
    {
        bool ok = ViewerOptions.TryParse(new[] { "machine.json", "--no-browser" }, out var options, out _);

        Assert.True(ok);
        Assert.True(options.NoBrowser);
    }

    [Fact]
    public void TryParse_PortWithoutValue_Fails()
    {
        bool ok = ViewerOptions.TryParse(new[] { "machine.json", "--port" }, out _, out var error);

        Assert.False(ok);
        Assert.Contains("--port", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("80.5")]
    [InlineData("+80")]
    public void TryParse_NonNumericPort_Fails(string port)
    {
        bool ok = ViewerOptions.TryParse(new[] { "--port", port }, out _, out var error);

        Assert.False(ok);
        Assert.Contains("Invalid port", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("65536")]
    [InlineData("99999999999")]
    public void TryParse_PortOutOfRange_Fails(string port)
    {
        bool ok = ViewerOptions.TryParse(new[] { "--port", port }, out _, out var error);

        Assert.False(ok);
        Assert.Contains("Invalid port", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("-p")]
    public void TryParse_UnknownOption_Fails(string option)
    {
        bool ok = ViewerOptions.TryParse(new[] { "machine.json", option }, out _, out var error);

        Assert.False(ok);
        Assert.Contains("Unknown option", error, StringComparison.Ordinal);
        Assert.Contains(option, error, StringComparison.Ordinal);
    }

    [Fact]
    public void TryParse_TwoFiles_Fails()
    {
        bool ok = ViewerOptions.TryParse(new[] { "a.json", "b.json" }, out _, out var error);

        Assert.False(ok);
        Assert.Contains("b.json", error, StringComparison.Ordinal);
    }

    [Fact]
    public void PrintUsage_WritesUsageWithOptions()
    {
        var writer = new StringWriter();

        ViewerOptions.PrintUsage(writer);

        var text = writer.ToString();
        Assert.Contains("Usage:", text, StringComparison.Ordinal);
        Assert.Contains("--port", text, StringComparison.Ordinal);
        Assert.Contains("--no-browser", text, StringComparison.Ordinal);
    }
}
