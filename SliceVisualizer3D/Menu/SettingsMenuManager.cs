using System;
using BeatSaberMarkupLanguage.GameplaySetup;
using BeatSaberMarkupLanguage.Settings;
using Zenject;

namespace SliceVisualizer3D.Menu;

/// <summary>
/// Registers the full settings page (Mod Settings) and the quick toggle tab (Gameplay Setup, on song select)
/// </summary>
internal class SettingsMenuManager : IInitializable, IDisposable
{
    private readonly SettingsMenu settingsMenu;
    private readonly GameplayTab gameplayTab;
    private readonly BSMLSettings bsmlSettings;
    private readonly GameplaySetup gameplaySetup;

    private const string MenuName = nameof(SliceVisualizer3D);

    private const string SettingsResourcePath = nameof(SliceVisualizer3D) + ".Menu.settings.bsml";
    private const string GameplayTabResourcePath = nameof(SliceVisualizer3D) + ".Menu.gameplay-tab.bsml";

    // BSMLSettings and GameplaySetup are bound by BSML. SiraUtil also lets us inject services from other mods.
    public SettingsMenuManager(SettingsMenu settingsMenu, GameplayTab gameplayTab, BSMLSettings bsmlSettings, GameplaySetup gameplaySetup)
    {
        this.settingsMenu = settingsMenu;
        this.gameplayTab = gameplayTab;
        this.bsmlSettings = bsmlSettings;
        this.gameplaySetup = gameplaySetup;
    }

    // Zenject will call IInitializable.Initialize for any menu bindings when the main menu loads for the first
    // time or when the game restarts internally, such as when settings are applied.
    public void Initialize()
    {
        // Adds a custom menu in the Mod Settings section of the main menu.
        bsmlSettings.AddSettingsMenu(MenuName, SettingsResourcePath, settingsMenu);
        // Adds a tab next to Modifiers on the song select screen.
        gameplaySetup.AddTab(MenuName, GameplayTabResourcePath, gameplayTab);
    }

    // Zenject will call IDisposable.Dispose for any menu bindings when the menu scene unloads.
    public void Dispose()
    {
        bsmlSettings.RemoveSettingsMenu(settingsMenu);
        gameplaySetup.RemoveTab(MenuName);
    }
}
