using System.Runtime.CompilerServices;
using IPA.Config.Stores;
using UnityEngine;

[assembly: InternalsVisibleTo(GeneratedStore.AssemblyVisibilityTarget)]

namespace SliceVisualizer3D;

internal class PluginConfig
{
    // Members must be 'virtual' if you want BSIPA to detect a value change and save the config automatically
    // You can assign a default value to be used when the config is first created by assigning one after '=' 
    // examples:
    // public virtual bool FeatureEnabled { get; set; } = true;
    // public virtual int NumValue { get; set; } = 42;
    // public virtual Color TheColor { get; set; } = new Color(0.12f, 0.34f, 0.56f);

    public virtual bool Enabled { get; set; } = true;
    public virtual bool FadeEnabled { get; set; } = true;
    public virtual bool ColorCutsEnabled { get; set; } = true;
    public virtual float NoteLifetime { get; set; } = 1f;
    public virtual float GridCenterX { get; set; } = 0f;
    public virtual float GridCenterY { get; set; } = 2.65f;
    public virtual float GridCenterZ { get; set; } = 6f;
    public virtual float NoteScale { get; set; } = 0.5f;
    public virtual float Spacing { get; set; } = 0.35f;
    public virtual float CutPlaneOverhang { get; set; } = 1.5f;
    public virtual float CutPlaneThickness { get; set; } = 0.04f;
    public virtual float LineWidth { get; set; } = 0.01f;
    /*
    /// <summary>
    /// This is called whenever BSIPA reads the config from disk (including when file changes are detected).
    /// </summary>
    public virtual void OnReload() { }

    /// <summary>
    /// Call this to force BSIPA to update the config file. This is also called by BSIPA if it detects the file was modified.
    /// </summary>
    public virtual void Changed() { }

    /// <summary>
    /// Call this to have BSIPA copy the values from <paramref name="other"/> into this config.
    /// </summary>
    public virtual void CopyFrom(PluginConfig other) { }
    */
}