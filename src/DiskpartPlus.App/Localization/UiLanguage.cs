using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace DiskpartPlus.App.Localization;

/// <summary>
/// Picks the UI language: whatever was chosen in the app, otherwise the Windows display language.
/// The choice is saved in %LocalAppData%\DiskpartPlus\settings.json.
/// </summary>
public static class UiLanguage
{
    public const string Flag = "--language";

    /// <summary>Languages with a translation. An empty code means "same as Windows".</summary>
    public static IReadOnlyList<(string Code, string Name)> Available =>
    [
        (string.Empty, Ui.Get("Language.WindowsDefault")),
        ("en", "English"),
        ("de", "Deutsch"),
    ];

    private static string SettingsPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskpartPlus", "settings.json");

    public static string Chosen { get; private set; } = string.Empty;

    /// <summary>Call once at startup, before any window or text is created.</summary>
    public static void Apply(string[] args)
    {
        Chosen = args.SkipWhile(a => a != Flag).Skip(1).FirstOrDefault() ?? Load();
        if (Chosen.Length == 0)
        {
            return;
        }

        try
        {
            var culture = CultureInfo.GetCultureInfo(Chosen);
            CultureInfo.DefaultThreadCurrentUICulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
            Chosen = string.Empty;
        }
    }

    /// <summary>Saves the choice and restarts the app in that language.</summary>
    public static void SwitchTo(string code)
    {
        if (code == Chosen)
        {
            return;
        }

        Save(code);
        // Passing it along too means the switch still works if the settings file couldn't be written.
        var arguments = code.Length > 0 ? $"{Flag} {code}" : string.Empty;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { UseShellExecute = true });
        Application.Current.Shutdown();
    }

    private static string Load()
    {
        try
        {
            using var file = File.OpenRead(SettingsPath);
            return JsonSerializer.Deserialize<Settings>(file)?.Language ?? string.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return string.Empty;
        }
    }

    private static void Save(string code)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new Settings(code)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not being able to save just means the choice lasts for this run only.
        }
    }

    private sealed record Settings(string Language);
}
