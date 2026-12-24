using System.Collections.Generic;
using NaughtyAttributes;
using Turnroot.Gameplay.Objects.Components;
using Turnroot.Utilities;
using Turnroot.Utilities.AbstractScripts;
using UnityEngine;

namespace Turnroot.GameSettings
{
    public enum MenuName
    {
        None,
        MainMenu,
        HubActionsMenu,
        SaveFileMenu,
        GameSettingsMenu,
        GraphicsMenu,
        ExploreMenu,
        AudioMenu,
        ControlsMenu,
        GameplayMenu,
        NewGameMenu,
        AvatarSettingsMenu,
        PreBattleMenu,
        PreBattleTeamMenu,
        PreBattleItemsMenu,
        PreBattleSkillsMenu,
        PreBattleSettingsMenu,
        PreBattleMapMenu,
        PreBattleSupportMenu,
        PrebattleUnitPositionsMenu,
        BattleActionSelectMenu,
    }

    [System.Serializable]
    public class MenuEntry
    {
        [HideInInspector]
        public MenuName menuName;

        [Tooltip("Prefab to instantiate for this menu")]
        public GameObject prefab;

        [System.NonSerialized]
        public GameObject activeInstance;
    }

    [CreateAssetMenu(
        fileName = "GamewideUiSettings",
        menuName = "Turnroot/Game Settings/UI/Gamewide UI Settings"
    )]
    public class GamewideUiSettings : SingletonScriptableObject<GamewideUiSettings>
    {
        [BoxGroup("Menu Prefabs"), HorizontalLine(color: EColor.Blue)]
        public MenuEntry MainMenu = new() { menuName = MenuName.MainMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry HubActionsMenu = new()
        {
            menuName = MenuName.HubActionsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry SaveFileMenu = new() { menuName = MenuName.SaveFileMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry GameSettingsMenu = new()
        {
            menuName = MenuName.GameSettingsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry GraphicsMenu = new() { menuName = MenuName.GraphicsMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry ExploreMenu = new() { menuName = MenuName.ExploreMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry AudioMenu = new() { menuName = MenuName.AudioMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry ControlsMenu = new() { menuName = MenuName.ControlsMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry GameplayMenu = new() { menuName = MenuName.GameplayMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry NewGameMenu = new() { menuName = MenuName.NewGameMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry AvatarSettingsMenu = new()
        {
            menuName = MenuName.AvatarSettingsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleMenu = new() { menuName = MenuName.PreBattleMenu, prefab = null };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleTeamMenu = new()
        {
            menuName = MenuName.PreBattleTeamMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleItemsMenu = new()
        {
            menuName = MenuName.PreBattleItemsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleSkillsMenu = new()
        {
            menuName = MenuName.PreBattleSkillsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleSettingsMenu = new()
        {
            menuName = MenuName.PreBattleSettingsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleMapMenu = new()
        {
            menuName = MenuName.PreBattleMapMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PreBattleSupportMenu = new()
        {
            menuName = MenuName.PreBattleSupportMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry PrebattleUnitPositionsMenu = new()
        {
            menuName = MenuName.PrebattleUnitPositionsMenu,
            prefab = null,
        };

        [BoxGroup("Menu Prefabs")]
        public MenuEntry BattleActionSelectMenu = new()
        {
            menuName = MenuName.BattleActionSelectMenu,
            prefab = null,
        };

        // Runtime cache of menu entries resolved from the per-menu serialized fields
        private readonly Dictionary<MenuName, MenuEntry> _menuEntryCache = new();

        [BoxGroup("Portraits"), Tooltip("Sprite to use when a unit portrait is missing")]
        public Sprite NoPortraitSprite;

        [System.Serializable]
        public class ItemTypeIcon
        {
            public ObjectSubtype Subtype;
            public Sprite Icon;
        }

        [BoxGroup("Shop Item Type Icons")]
        [Tooltip("Assign icons by object subtype.")]
        public ItemTypeIcon[] ItemTypeIcons;

        [System.Serializable]
        public class LetterIconMapping
        {
            [Tooltip("Sprite for S-letter aptitude")]
            public Sprite S;

            [Tooltip("Sprite for A-letter aptitude")]
            public Sprite A;

            [Tooltip("Sprite for B-letter aptitude")]
            public Sprite B;

            [Tooltip("Sprite for C-letter aptitude")]
            public Sprite C;

            [Tooltip("Sprite for D-letter aptitude")]
            public Sprite D;

            [Tooltip("Sprite for E-letter aptitude")]
            public Sprite E;
        }

        [BoxGroup("Aptitude Letter Icons")]
        public LetterIconMapping LetterIcons = new();

        protected override void OnEnable()
        {
            base.OnEnable();
            _menuEntryCache.Clear();
        }

        private MenuEntry GetMenuBinding(MenuName menuName) =>
            menuName switch
            {
                MenuName.MainMenu => MainMenu,
                MenuName.HubActionsMenu => HubActionsMenu,
                MenuName.SaveFileMenu => SaveFileMenu,
                MenuName.GameSettingsMenu => GameSettingsMenu,
                MenuName.GraphicsMenu => GraphicsMenu,
                MenuName.ExploreMenu => ExploreMenu,
                MenuName.AudioMenu => AudioMenu,
                MenuName.ControlsMenu => ControlsMenu,
                MenuName.GameplayMenu => GameplayMenu,
                MenuName.NewGameMenu => NewGameMenu,
                MenuName.AvatarSettingsMenu => AvatarSettingsMenu,
                MenuName.PreBattleMenu => PreBattleMenu,
                MenuName.PreBattleTeamMenu => PreBattleTeamMenu,
                MenuName.PreBattleItemsMenu => PreBattleItemsMenu,
                MenuName.PreBattleSkillsMenu => PreBattleSkillsMenu,
                MenuName.PreBattleSettingsMenu => PreBattleSettingsMenu,
                MenuName.PreBattleMapMenu => PreBattleMapMenu,
                MenuName.PreBattleSupportMenu => PreBattleSupportMenu,
                MenuName.PrebattleUnitPositionsMenu => PrebattleUnitPositionsMenu,
                MenuName.BattleActionSelectMenu => BattleActionSelectMenu,
                _ => null,
            };

        public MenuEntry GetMenuEntry(MenuName menuName)
        {
            if (menuName == MenuName.None)
            {
                $"Menu entry for {menuName} not found.".LogError();
                return null;
            }

            if (_menuEntryCache.TryGetValue(menuName, out var cached))
            {
                return cached;
            }

            var binding = GetMenuBinding(menuName);
            var entry = binding ?? new MenuEntry { menuName = menuName, prefab = null };

            _menuEntryCache[menuName] = entry;
            return entry;
        }

        public MenuEntry GetPreBattleMenu() => GetMenuEntry(MenuName.PreBattleMenu);

        public MenuEntry GetGameSettingsGraphicsMenu() => GetMenuEntry(MenuName.GraphicsMenu);

        public MenuEntry GetGameSettingsGameplayMenu() => GetMenuEntry(MenuName.GameplayMenu);

        public MenuEntry GetGameSettingsMenu() => GetMenuEntry(MenuName.GameSettingsMenu);

        public MenuEntry GetGameSettingsAudioMenu() => GetMenuEntry(MenuName.AudioMenu);

        public MenuEntry GetGameSettingsExploreMenu() => GetMenuEntry(MenuName.ExploreMenu);

        public MenuEntry GetGameSettingsControlsMenu() => GetMenuEntry(MenuName.ControlsMenu);

        public MenuEntry GetPrebattleMapMenu() => GetMenuEntry(MenuName.PreBattleMapMenu);

        public MenuEntry GetPrebattleUnitsMenu() => GetMenuEntry(MenuName.PreBattleTeamMenu);

        public MenuEntry GetHubActionsMenu() => GetMenuEntry(MenuName.HubActionsMenu);

        public MenuEntry GetPrebattleUnitPositionsMenu() =>
            GetMenuEntry(MenuName.PrebattleUnitPositionsMenu);

        public MenuEntry GetBattleActionSelectMenu() =>
            GetMenuEntry(MenuName.BattleActionSelectMenu);

        [BoxGroup("Menu Styles"), HorizontalLine(color: EColor.Green)]
        [Range(0f, 10f)]
        public float MenuButtonSpacing = 2f;

        [Range(0f, 1.5f)]
        [BoxGroup("Transitions")]
        public float MenuFadeTime = .75f;

        [
            Range(0f, 5f),
            Tooltip("Minimum time (seconds) to show loading screen, even if scene loads faster.")
        ]
        [BoxGroup("Transitions")]
        public float MinimumLoadingTime = 0.5f;

        [
            Range(0f, 5f),
            Tooltip("Time (seconds) to wait for loading UI to fade in before starting scene load.")
        ]
        [BoxGroup("Transitions")]
        public float LoadingFadeInTime = 0.75f;

        [
            Range(0f, 1.5f),
            Tooltip("Fade time for internal menu transitions (should be shorter than MenuFadeTime)")
        ]
        [BoxGroup("Transitions")]
        public float MenuInternalTransitionTime = .15f;

        [Tooltip(
            "Additional buffer (seconds) to wait after UIFade.lerpTime when doing menu fade transitions"
        )]
        [BoxGroup("Transitions")]
        public float MenuFadeBuffer = 0.1f;

        [BoxGroup("Radial Menu"), HorizontalLine(color: EColor.Yellow)]
        [Tooltip("Default normal color for radial menu segments")]
        public Color RadialMenuNormalColor = Color.white;

        [Tooltip("Default selected color for radial menu segments")]
        [BoxGroup("Radial Menu")]
        public Color RadialMenuSelectedColor = new(1f, 0.8f, 0f);

        [Range(0f, 1f), Tooltip("Inner radius for radial menus (0-1, percent of total radius)")]
        [BoxGroup("Radial Menu")]
        public float RadialMenuInnerRadius = 0.3f;

        [Range(0f, 0.2f), Tooltip("Gap between radial segments (0-1)")]
        [BoxGroup("Radial Menu")]
        public float RadialMenuSegmentGap = 0.02f;

        [BoxGroup("Radial Menu Content")]
        [Tooltip("Show icons in radial menus")]
        public bool RadialMenuHaveIcons = true;

        [Tooltip("Show labels in radial menus")]
        [BoxGroup("Radial Menu Content")]
        public bool RadialMenuHaveLabels = true;

        [BoxGroup("Radial Menu Input")]
        [Tooltip(
            "When on, quickly pressing the opposite direction snaps selection to the center item, and releasing the gamepad stick returns to center. When off, stepping cycles through all items including the center, and releasing the stick keeps the current selection."
        )]
        public bool RadialMenuReverseSnapsToCenter = false;

        [BoxGroup("Radial Menu Input")]
        [Range(0f, 1f), Tooltip("Joystick deadzone for radial menu navigation")]
        public float RadialMenuJoystickDeadzone = 0.3f;

        [Range(0f, 2f), Tooltip("Initial delay before navigation repeat starts (seconds)")]
        [BoxGroup("Radial Menu Input")]
        public float RadialMenuNavigationInitialDelay = 0.4f;

        [Range(0f, 0.5f), Tooltip("Delay between navigation repeats (seconds)")]
        [BoxGroup("Radial Menu Input")]
        public float RadialMenuNavigationRepeatDelay = 0.08f;

        [BoxGroup("Radial Menu Layout")]
        [Range(200f, 2000f), Tooltip("Default radius for radial menus in pixels")]
        public float RadialMenuDefaultRadiusPixels = 800f;

        [BoxGroup("Button Settings"), HorizontalLine(color: EColor.Orange)]
        public Color GridListFilmstripButtonSelectedColor = Color.yellow;

        [
            BoxGroup("Menu Canvas"),
            Space,
            Tooltip("Prefab for menu canvas with back button that appears in menu states")
        ]
        public GameObject MenuCanvasPrefab;

        [
            BoxGroup("Battle Graphics"),
            HorizontalLine(color: EColor.Pink),
            Range(0.1f, 10f),
            InfoBox(
                "Scale applied to models on the battle map- units, weapons, objects, effects, all of it.You'll want to adjust this based on the size of your map grids. Obviously, you need to keep your scale consistent in your 3DCC program!"
            )
        ]
        public float ModelsScale = 5f;

        [BoxGroup("Battle Graphics")]
        public GameObject PassiveSkillOverlayPrefab;

        [BoxGroup("Battle Graphics")]
        public GameObject TerrainInfoOverlayPrefab;

        [BoxGroup("Battle Graphics")]
        public GameObject BattleCursorPrefab;

        [BoxGroup("Battle Graphics")]
        public Vector3 BattleCursorOffset = new(0f, 1f, 0.2f);

        [Range(0.1f, 1f)]
        [BoxGroup("Battle Camera")]
        public float CameraPanSpeed = 0.6f;

        [Range(0.01f, .3f)]
        [BoxGroup("Battle Camera")]
        public float CameraPanStopDistance = 0.01f;

        [
            Range(0.05f, 2f),
            Tooltip(
                "Duration in seconds for animated camera rotations (clockwise/counterclockwise)"
            )
        ]
        [BoxGroup("Battle Camera")]
        public float CameraRotationDuration = 0.3f;

        [BoxGroup("Map Conditions"), HorizontalLine(color: EColor.Blue)]
        public Sprite timeDayImage;

        [BoxGroup("Map Conditions")]
        public Sprite timeNightImage;

        [BoxGroup("Map Conditions")]
        public Sprite timeDawnImage;

        [BoxGroup("Map Conditions")]
        public Sprite timeSunsetImage;

        [BoxGroup("Map Conditions")]
        public Sprite temperatureVeryColdImage;

        [BoxGroup("Map Conditions")]
        public Sprite temperatureVeryHotImage;

        [BoxGroup("Map Conditions")]
        public Sprite isRainingImage;

        [BoxGroup("Map Conditions")]
        public Sprite isSnowingImage;

        [BoxGroup("Map Conditions")]
        public Sprite isFoggyImage;

        [BoxGroup("Map Conditions")]
        public Sprite isStormyImage;

        [BoxGroup("Map Conditions")]
        public Sprite isWindyImage;

        [BoxGroup("Map Conditions")]
        public Sprite clearImage;

        [BoxGroup("Map Conditions")]
        public Sprite isUnderwaterImage;

        [BoxGroup("Map Conditions")]
        public Sprite isSwampyImage;

        [BoxGroup("Map Conditions")]
        public Sprite isUndergroundImage;

        [BoxGroup("Map Conditions")]
        public Sprite isDesertImage;

        [BoxGroup("Map Conditions")]
        public Sprite isRockyImage;

        [BoxGroup("Map Conditions")]
        public Sprite isVolcanicImage;

        [BoxGroup("Map Rendering"), HorizontalLine(color: EColor.Blue)]
        [Tooltip("Cell size in pixels used when rendering map images and minimaps")]
        public int MapCellSize = 32;

        [Tooltip("Resources-relative path where map icons are stored (trailing slash optional)")]
        [BoxGroup("Map Rendering")]
        public string MapIconPath = "EditorSettings/MapGridEditorIcons/";

        [BoxGroup("Map Rendering")]
        public Color MapGridLineColor = new(0.3f, 0.3f, 0.3f, 1f);

        [BoxGroup("Map Rendering")]
        public Color MapBlackCellColor = Color.black;

        [BoxGroup("Map Rendering")]
        public Color MapDarkGrayTerrainColor = new(0.3f, 0.3f, 0.3f, 1f);

        [BoxGroup("Map Rendering")]
        public Color MapLightGrayTerrainColor = new(0.2f, 0.2f, 0.2f, 1f);

        [BoxGroup("Map Rendering")]
        public Color MapBlueSpawnColor = new(0.2f, 0.5f, 1f, 1f);

        // Map rendering getters for external consumers
        public int GetMapCellSize() => MapCellSize;

        public string GetMapIconPath() => MapIconPath;

        public Color GetMapGridLineColor() => MapGridLineColor;

        public Color GetMapBlackCellColor() => MapBlackCellColor;

        public Color GetMapDarkGrayTerrainColor() => MapDarkGrayTerrainColor;

        public Color GetMapLightGrayTerrainColor() => MapLightGrayTerrainColor;

        public Color GetMapBlueSpawnColor() => MapBlueSpawnColor;

        [BoxGroup("Conversation UI"), HorizontalLine(color: EColor.Pink)]
        public GameObject ConversationUiPrefab;

        [BoxGroup("Conversation UI")]
        public GameObject ConversationChoiceButtonPrefab;

        [BoxGroup("Battle UI"), HorizontalLine(color: EColor.Red)]
        public Color AllyHpColor = new(0.0f, 0.6f, 0.8f, 1f);

        [BoxGroup("Battle UI")]
        public Color EnemyHpColor = new(0.8f, 0.2f, 0.0f, 1f);

        [BoxGroup("Battle UI")]
        public Color NpcHpColor = new(0.9f, 0.7f, 0.0f, 1f);

        [BoxGroup("Battle UI")]
        public Color AllyHpBorderColor = new(0.0f, 0.6f, 0.8f, 1f);

        [BoxGroup("Battle UI")]
        public Color EnemyHpBorderColor = new(0.8f, 0.2f, 0.0f, 1f);

        [BoxGroup("Battle UI")]
        public Color NpcHpBorderColor = new(0.9f, 0.7f, 0.0f, 1f);

        [BoxGroup("Battle UI")]
        public float HpGaugeOverlayScale = 1.5f;

        [BoxGroup("Battle UI")]
        public GameObject HpGaugeOverlayPrefab;

        [BoxGroup("Battle UI")]
        public GameObject EquippedWeaponTypeOverlayPrefab;

        [BoxGroup("Battle UI")]
        public Vector3 HpGaugeOverlayOffset = new(0f, 2f, 0f);

        [BoxGroup("Battle UI")]
        public Vector3 EquippedWeaponTypeOverlayOffset = new(0f, 2f, 0f);

        [BoxGroup("Battle UI")]
        public float EquippedWeaponTypeOverlayScale = .3f;

        [BoxGroup("Battle Grid")]
        [Tooltip(
            "Flat quad with the Turnroot/BattleGridBorder material. Instanced once per battle grid point."
        )]
        public GameObject BattleGridBorderPrefab;

        [BoxGroup("Battle Grid")]
        public Color GridBorderColor = new(1f, 1f, 1f, 1f);

        [BoxGroup("Battle Grid")]
        public float ShimmerGridBorders = .3f;
    }
}
