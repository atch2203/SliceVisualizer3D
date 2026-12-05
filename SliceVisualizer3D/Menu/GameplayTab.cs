using BeatSaberMarkupLanguage.Attributes;
using Zenject;

namespace SliceVisualizer3D.Menu;

/// <summary>
/// Host for gameplay-tab.bsml, the quick on/off tab next to Modifiers on song select
/// </summary>
internal class GameplayTab
{
    [Inject]
    private readonly PluginConfig _config = null!;

    [UIValue("enabled")]
    private bool Enabled
    {
        get => _config.Enabled;
        set => _config.Enabled = value;
    }
}
