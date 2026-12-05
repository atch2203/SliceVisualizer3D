using IPA;
using IPA.Config.Stores;
using IPA.Loader;
using SiraUtil.Zenject;
using SliceVisualizer3D.Installers;
using IpaLogger = IPA.Logging.Logger;
using IpaConfig = IPA.Config.Config;

namespace SliceVisualizer3D;

[Plugin(RuntimeOptions.DynamicInit), NoEnableDisable]
internal class Plugin
{
    internal static IpaLogger Log { get; private set; } = null!;

    // Methods with [Init] are called when the plugin is first loaded by IPA.
    // All the parameters are provided by IPA and are optional.
    // The constructor is called before any method with [Init]. Only use [Init] with one constructor.
    [Init]
    public Plugin(IpaLogger ipaLogger, IpaConfig ipaConfig, Zenjector zenjector, PluginMetadata pluginMetadata)
    {
        Log = ipaLogger;
        zenjector.UseLogger(Log);

        // Creates an instance of PluginConfig used by IPA to load and store config values
        var pluginConfig = ipaConfig.Generated<PluginConfig>();

        // Binds the PluginConfig app-wide, so the settings menu and the gameplay code share the same instance
        zenjector.Install(Location.App, container => container.BindInstance(pluginConfig).AsSingle());

        // Instructs SiraUtil to use this installer when a standard map starts
        // The PluginConfig is used as a constructor parameter for SVInstaller, so pass it to zenjector.Install()
        zenjector.Install<SVInstaller>(Location.StandardPlayer, pluginConfig);

        // Instructs SiraUtil to use this installer when the main menu initializes
        zenjector.Install<SVMenuInstaller>(Location.Menu);
            
        Log.Info($"{pluginMetadata.Name} {pluginMetadata.HVersion} initialized.");
    }
}