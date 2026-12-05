using Zenject;
using SliceVisualizer3D.Menu;

namespace SliceVisualizer3D.Installers;

// This particular installer relates to bindings that are used in the main menu. It is related to the
// MainSettingsMenuViewControllersInstaller installer in the base game, and its InstallBindings is called when the
// game first loads into the main menu, and after settings are applied, which causes an internal reload of the game.

internal class SVMenuInstaller : Installer
{
    public override void InstallBindings()
    {
        // This will create a single instance of the type SettingsMenuManager and implement its interfaces
        // The BindInterfacesTo shortcut is useful since you don't want to write out and remember every base type:
        // Container.Bind(typeof(IInitializable, typeof(IDisposable)).To<SettingsMenuManager>().AsSingle();
        // Is the same as:
        Container.BindInterfacesTo<SettingsMenuManager>().AsSingle();

        // Single instances of the two UI hosts, so they can be injected into SettingsMenuManager
        Container.Bind<SettingsMenu>().AsSingle();
        Container.Bind<GameplayTab>().AsSingle();
    }
}