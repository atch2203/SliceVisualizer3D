using System;
using System.Reflection;
using IPA.Logging.Printers;
using SliceVisualizer3D.Core;
using Zenject;
using Object = UnityEngine.Object;

namespace SliceVisualizer3D.Installers;

// An installer is where related bindings are grouped together. A binding sets up an object for injection.
// Zenject will handle object creation and figure out what needs to be injected automatically.
// It's recommended to check the Zenject documentation to learn more about dependency injection and why it exists.
// https://github.com/Mathijs-Bakker/Extenject?tab=readme-ov-file#what-is-dependency-injection

// This particular installer relates to bindings that are used during Beat Saber's initialization, and are made
// available in any context, whether that be in the menu, or during a map.
// It is related to the PCAppInit installer in the base game.

internal class SVInstaller : Installer
{
    private readonly PluginConfig pluginConfig;

    public SVInstaller(PluginConfig pluginConfig)
    {
        this.pluginConfig = pluginConfig;
    }

    public override void InstallBindings()
    {
        BeatmapObjectsInstaller beatmapObjectsInstaller  = Object.FindFirstObjectByType<BeatmapObjectsInstaller>();
        if (beatmapObjectsInstaller == null)
        {
            Plugin.Log.Error("No BeatmapObjectsInstaller found, something is seriously wrong!");
            return;
        }

        Type beatmapObjectsType = beatmapObjectsInstaller.GetType();
        if (beatmapObjectsType == null) return;
        FieldInfo? prefabOptional = beatmapObjectsType.GetField("_normalBasicNotePrefab", BindingFlags.NonPublic | BindingFlags.Instance);
        if (prefabOptional == null)
        {
            Plugin.Log.Error("Prefab optional field not found!");
            return;
        }
        GameNoteController prefab = (GameNoteController) prefabOptional.GetValue(beatmapObjectsInstaller);

        // The wall prefab supplies a translucent material for cut planes. Optional: without it, planes are opaque.
        FieldInfo? obstacleField = beatmapObjectsType.GetField("_obstaclePrefab", BindingFlags.NonPublic | BindingFlags.Instance);
        ObstacleController? obstaclePrefab = obstacleField?.GetValue(beatmapObjectsInstaller) as ObstacleController;
        if (obstaclePrefab == null)
        {
            Plugin.Log.Warn("Obstacle prefab not found; cut planes will be opaque");
        }

        // This allows the same instance of PluginConfig to be injected into in any class anywhere in the plugin
        Container.BindInstance(pluginConfig).AsSingle();

        // This will create a single instance of the type ExampleController and implement its interfaces
        // The BindInterfacesTo shortcut is useful since you don't want to write out and remember every base type:
        // Container.Bind(typeof(IInitializable, typeof(IDisposable)).To<ExampleController>().AsSingle();
        Container.BindInterfacesTo<SVGameController>().AsSingle();
        
        Container.BindInstance(prefab).WithId("SVNotePrefab");
        if (obstaclePrefab != null)
        {
            Container.BindInstance(obstaclePrefab).WithId("SVObstaclePrefab");
        }
    }
}