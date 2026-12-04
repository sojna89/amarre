using Avalonia.Data;
using Remotely.Desktop.Shared.Localization;

namespace Remotely.Desktop.UI.Localization;

/// <summary>
/// Texte traduit dans une vue : <c>Text="{l:T desktop.main.copy}"</c>
/// (<c>xmlns:l="using:Remotely.Desktop.UI.Localization"</c>). Suit la langue reçue du serveur.
/// </summary>
public sealed class TExtension(string key)
{
    public string Key { get; } = key;

    public ReflectionBinding ProvideValue(IServiceProvider serviceProvider) =>
        new(nameof(LocalizedText.Value))
        {
            Source = DesktopText.Observe(Key),
            Mode = BindingMode.OneWay,
        };
}
