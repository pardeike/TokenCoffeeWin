namespace TokenCoffee.App;

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

public sealed record AppRuntimeOptions(
    bool DemoMode,
    bool OpenPanel,
    bool EvidenceMode,
    AppThemeMode ThemeMode,
    string? ExportDiagnosticsPath,
    bool MockCodexAuth = false)
{
    public static AppRuntimeOptions Current { get; set; } = new(false, false, false, AppThemeMode.System, null);

    public static AppRuntimeOptions Parse(IReadOnlyList<string> args)
    {
        static bool Has(IReadOnlyList<string> args, string value) =>
            args.Any(arg => string.Equals(arg, value, StringComparison.OrdinalIgnoreCase));

        return new AppRuntimeOptions(
            Has(args, "--demo"),
            Has(args, "--open-panel"),
            Has(args, "--evidence"),
            ParseThemeMode(args),
            ParseValue(args, "--export-diagnostics"),
            Has(args, "--mock-codex-auth"));
    }

    private static AppThemeMode ParseThemeMode(IReadOnlyList<string> args)
    {
        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            string? value = null;
            if (arg.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))
            {
                value = arg["--theme=".Length..];
            }
            else if (string.Equals(arg, "--theme", StringComparison.OrdinalIgnoreCase) && index + 1 < args.Count)
            {
                value = args[index + 1];
            }

            if (value is not null)
            {
                return value.ToLowerInvariant() switch
                {
                    "dark" => AppThemeMode.Dark,
                    "light" => AppThemeMode.Light,
                    "system" => AppThemeMode.System,
                    _ => AppThemeMode.System
                };
            }
        }

        return AppThemeMode.System;
    }

    private static string? ParseValue(IReadOnlyList<string> args, string name)
    {
        var equalsPrefix = $"{name}=";
        for (var index = 0; index < args.Count; index++)
        {
            var arg = args[index];
            if (arg.StartsWith(equalsPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return arg[equalsPrefix.Length..];
            }

            if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase) && index + 1 < args.Count)
            {
                return args[index + 1];
            }
        }

        return null;
    }
}
