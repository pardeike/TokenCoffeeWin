using TokenCoffee.App;

namespace TokenCoffee.Tests;

public sealed class AppRuntimeOptionsTests
{
    [Theory]
    [InlineData("--theme=dark", AppThemeMode.Dark)]
    [InlineData("--theme=light", AppThemeMode.Light)]
    [InlineData("--theme=system", AppThemeMode.System)]
    public void ParseAcceptsThemeEqualsForm(string argument, AppThemeMode expected)
    {
        var options = AppRuntimeOptions.Parse([argument]);

        Assert.Equal(expected, options.ThemeMode);
    }

    [Fact]
    public void ParseAcceptsThemeValueForm()
    {
        var options = AppRuntimeOptions.Parse(["--demo", "--theme", "dark"]);

        Assert.True(options.DemoMode);
        Assert.Equal(AppThemeMode.Dark, options.ThemeMode);
    }

    [Fact]
    public void ParseAcceptsDiagnosticsExportPath()
    {
        var options = AppRuntimeOptions.Parse(["--export-diagnostics", "diag.json"]);

        Assert.Equal("diag.json", options.ExportDiagnosticsPath);
    }

    [Fact]
    public void ParseAcceptsDiagnosticsExportEqualsForm()
    {
        var options = AppRuntimeOptions.Parse(["--export-diagnostics=diag.json"]);

        Assert.Equal("diag.json", options.ExportDiagnosticsPath);
    }

    [Fact]
    public void ParseAcceptsMockCodexAuthFlag()
    {
        var options = AppRuntimeOptions.Parse(["--mock-codex-auth"]);

        Assert.True(options.MockCodexAuth);
    }
}
