using DiskpartPlus.Core.Localization;

namespace DiskpartPlus.App.Localization;

/// <summary>The app's own text. English is in Strings.resx, translations in Strings.xx.resx.</summary>
public static class Ui
{
    private static readonly TextSource Source = new("DiskpartPlus.App.Localization.Strings", typeof(Ui).Assembly);

    public static string Get(string key) => Source.Get(key);

    public static string Format(string key, params object?[] args) => Source.Format(key, args);
}
