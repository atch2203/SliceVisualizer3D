using BeatSaberMarkupLanguage.Attributes;
using Zenject;

namespace SliceVisualizer3D.Menu;

/// <summary>
/// Host for settings.bsml (Mod Settings): each [UIValue] reads and writes PluginConfig directly,
/// and BSIPA saves the config whenever a value changes
/// </summary>
internal class SettingsMenu
{
    [Inject]
    private readonly PluginConfig _config = null!;

    [UIValue("enabled")]
    private bool Enabled
    {
        get => _config.Enabled;
        set => _config.Enabled = value;
    }

    [UIValue("color-cuts")]
    private bool ColorCuts
    {
        get => _config.ColorCutsEnabled;
        set => _config.ColorCutsEnabled = value;
    }
    
    [UIValue("fade-notes")]
    private bool FadeNotes
    {
        get => _config.FadeEnabled;
        set => _config.FadeEnabled = value;
    }
    
    [UIValue("note-lifetime")]
    private float NoteLifetime
    {
        get => _config.NoteLifetime;
        set => _config.NoteLifetime = value;
    }

    [UIValue("note-scale")]
    private float NoteScale
    {
        get => _config.NoteScale;
        set => _config.NoteScale = value;
    }

    [UIValue("spacing")]
    private float Spacing
    {
        get => _config.Spacing;
        set => _config.Spacing = value;
    }

    [UIValue("grid-center-x")]
    private float GridCenterX
    {
        get => _config.GridCenterX;
        set => _config.GridCenterX = value;
    }

    [UIValue("grid-center-y")]
    private float GridCenterY
    {
        get => _config.GridCenterY;
        set => _config.GridCenterY = value;
    }

    [UIValue("grid-center-z")]
    private float GridCenterZ
    {
        get => _config.GridCenterZ;
        set => _config.GridCenterZ = value;
    }

    [UIValue("cut-plane-overhang")]
    private float CutPlaneOverhang
    {
        get => _config.CutPlaneOverhang;
        set => _config.CutPlaneOverhang = value;
    }

    [UIValue("cut-plane-thickness")]
    private float CutPlaneThickness
    {
        get => _config.CutPlaneThickness;
        set => _config.CutPlaneThickness = value;
    }

    [UIValue("line-width")]
    private float LineWidth
    {
        get => _config.LineWidth;
        set => _config.LineWidth = value;
    }
}
