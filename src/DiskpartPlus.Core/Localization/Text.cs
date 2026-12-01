using System.Globalization;
using System.Reflection;
using System.Resources;

namespace DiskpartPlus.Core.Localization;

/// <summary>
/// Looks up text in the current UI language. English lives in Strings.resx and every other
/// language in Strings.xx.resx next to it. Anything missing from a translation falls back to English.
/// </summary>
public sealed class TextSource(string baseName, Assembly assembly)
{
    private readonly ResourceManager _resources = new(baseName, assembly);

    /// <summary>Returns the key itself if there's no text for it, so plain names like "FAT32" pass straight through.</summary>
    public string Get(string key) => _resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public string Format(string key, params object?[] args) => string.Format(CultureInfo.CurrentCulture, Get(key), args);
}

/// <summary>The engine's own text: plan steps, problems and partition type names.</summary>
public static class Text
{
    private static readonly TextSource Source = new("DiskpartPlus.Core.Localization.Strings", typeof(Text).Assembly);

    public static string Get(string key) => Source.Get(key);

    public static string Format(string key, params object?[] args) => Source.Format(key, args);
}
