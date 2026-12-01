using System.Windows.Markup;

namespace DiskpartPlus.App.Localization;

/// <summary>Lets XAML say {l:Tr Main.Refresh} instead of hard-coding English.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension()
    {
    }

    public TrExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => Ui.Get(Key);
}
