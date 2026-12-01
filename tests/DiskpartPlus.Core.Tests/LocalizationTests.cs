using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DiskpartPlus.Core.Models;
using DiskpartPlus.Core.Operations;
using DiskpartPlus.Core.Partitions;

namespace DiskpartPlus.Core.Tests;

/// <summary>
/// Keeps the text files honest: every key the code asks for exists, nothing is left unused,
/// and translations have the same {0} placeholders as the English.
/// </summary>
public partial class LocalizationTests
{
    // Translations that should cover every key. Others are allowed to be partial and fall back to English.
    private static readonly string[] CompleteLanguages = ["de"];

    [Theory]
    [InlineData("Core")]
    [InlineData("App")]
    public void Every_key_used_in_code_exists(string set)
    {
        var (english, _, used) = Load(set);
        var missing = used.Where(k => !english.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, "Missing from Strings.resx: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("Core")]
    [InlineData("App")]
    public void No_unused_text(string set)
    {
        var (english, sources, _) = Load(set);
        var unused = english.Keys.Where(k => !sources.Contains($"\"{k}\"") && !sources.Contains($"Tr {k}}}")).ToList();
        Assert.True(unused.Count == 0, "Not used anywhere: " + string.Join(", ", unused));
    }

    [Theory]
    [InlineData("Core")]
    [InlineData("App")]
    public void Translations_match_the_english(string set)
    {
        var (english, _, _) = Load(set);
        foreach (var (language, strings) in Translations(set))
        {
            foreach (var (key, value) in strings)
            {
                Assert.True(english.TryGetValue(key, out var original), $"{language}: {key} isn't in the English file any more.");
                Assert.True(Placeholders(original!).SetEquals(Placeholders(value)), $"{language}: {key} has different placeholders.");
            }

            if (CompleteLanguages.Contains(language))
            {
                var missing = english.Keys.Where(k => !strings.ContainsKey(k)).ToList();
                Assert.True(missing.Count == 0, $"{language} is missing: " + string.Join(", ", missing));
            }
        }
    }

    [Fact]
    public void Engine_text_follows_the_ui_language()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("Datenträger 1 bereinigen", new CleanDisk(1).Describe());
            Assert.Equal("Windows-Wiederherstellung", PartitionTypes.WindowsRecovery.Name);
            Assert.Equal("FAT32", PartitionTypes.MbrFat32.Name);

            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-GB");
            Assert.Equal("Clean disk 1", new CleanDisk(1).Describe());
            Assert.Equal("Windows recovery", PartitionTypes.WindowsRecovery.Name);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    [Fact]
    public void Sizes_use_the_local_decimal_separator()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("1,5 GB", ByteSize.FromMegabytes(1536).ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static (Dictionary<string, string> English, string Sources, HashSet<string> Used) Load(string set)
    {
        var root = RepoRoot();
        var english = ReadResx(Path.Combine(root, "src", $"DiskpartPlus.{set}", "Localization", "Strings.resx"));

        var folders = set == "Core" ? new[] { "DiskpartPlus.Core", "DiskpartPlus.Windows" } : ["DiskpartPlus.App"];
        var sources = string.Join("\n", folders
            .SelectMany(f => Directory.EnumerateFiles(Path.Combine(root, "src", f), "*.*", SearchOption.AllDirectories))
            .Where(f => (f.EndsWith(".cs") || f.EndsWith(".xaml")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Select(File.ReadAllText));

        var calls = set == "Core" ? CoreCall() : AppCall();
        var used = calls.Matches(sources).Select(m => m.Groups["key"].Value).ToHashSet();
        if (set == "Core")
        {
            used.UnionWith(TypeKey().Matches(sources).Select(m => m.Groups["key"].Value));
        }

        return (english, sources, used);
    }

    private static IEnumerable<(string Language, Dictionary<string, string> Strings)> Translations(string set)
    {
        var folder = Path.Combine(RepoRoot(), "src", $"DiskpartPlus.{set}", "Localization");
        foreach (var file in Directory.EnumerateFiles(folder, "Strings.*.resx"))
        {
            yield return (Path.GetFileName(file).Split('.')[1], ReadResx(file));
        }
    }

    private static Dictionary<string, string> ReadResx(string path) =>
        XDocument.Load(path).Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty);

    private static HashSet<string> Placeholders(string text) => Placeholder().Matches(text).Select(m => m.Value).ToHashSet();

    private static string RepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "DiskpartPlus.slnx")))
        {
            folder = folder.Parent;
        }

        // The local runner sits next to the repo rather than inside it.
        return folder?.FullName ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "diskpart-plus"));
    }

    [GeneratedRegex(@"Text\.(?:Get|Format)\(\s*""(?<key>[^""]+)""|[?:] ""(?<key>(?:Op|Issue|Exit)\.[\w.]+)""|=> ""(?<key>(?:Op|Issue|Exit)\.[\w.]+)""")]
    private static partial Regex CoreCall();

    [GeneratedRegex(@"Ui\.(?:Get|Format)\(\s*""(?<key>[^""]+)""|\{l:Tr (?<key>[\w.]+)\}|[?:] ""(?<key>[A-Z]\w+\.[\w.]+)""|=> ""(?<key>[A-Z]\w+\.[\w.]+)""")]
    private static partial Regex AppCall();

    [GeneratedRegex(@"""(?<key>Type\.[\w.]+)""")]
    private static partial Regex TypeKey();

    [GeneratedRegex(@"\{\d+(?:[,:][^}]*)?\}")]
    private static partial Regex Placeholder();
}
