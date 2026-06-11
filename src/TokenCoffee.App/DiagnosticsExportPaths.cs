namespace TokenCoffee.App;

public static class DiagnosticsExportPaths
{
    public static string DefaultForecastDiagnosticsPath(DateTimeOffset generatedAt)
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TokenCoffee",
            "Diagnostics");
        var fileName = $"TokenCoffee-ForecastDiagnostics-{generatedAt:yyyyMMdd-HHmmss}.json";
        return Path.Combine(directory, fileName);
    }
}
