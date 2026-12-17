using Turnroot.Gameplay.NonCombatScenes.Hub.Docks;
using Turnroot.Gameplay.NonCombatScenes.Hub.Shop;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using Turnroot.Utilities.Weather;
using UnityEngine;

namespace Turnroot.Gameplay.NonCombatScenes.Hub
{
    public partial class HubManager : MonoBehaviour
    {
        #region Unity Lifecycle

        private void OnEnable()
        {
            HubManager.SetCurrent(this);
            _brain ??= Brain.Brain.Instance;

            if (ValidateRequired(InputProvider, nameof(InputProvider), nameof(OnEnable)))
            {
                InputProvider.OnInput += HandleInput;
            }
        }

        private void OnDisable()
        {
            if (ValidateRequired(InputProvider, nameof(InputProvider), nameof(OnDisable)))
            {
                InputProvider.OnInput -= HandleInput;
            }

            if (_hubEventsSubscribed)
            {
                if (_brain != null)
                {
                    _brain.OnGameDateChanged -= HandleGameDateChanged;
                    _brain.OnCharacterBirthdayThisWeek -= HandleCharacterBirthdayThisWeek;
                }
                _hubEventsSubscribed = false;
            }

            if (_longTermMemorySubscription && _brain != null)
            {
                _brain.OnLongTermMemoryInitialized -= HandleLongTermMemoryInitialized;
                _longTermMemorySubscription = false;
            }

            _hubInitialized = false;

            // Reset cursor state in case look mode was active when this component disabled.
            RestoreLookCursorState();
        }

        private bool _hubInitialized = false;
        private bool _hubEventsSubscribed;
        private bool _longTermMemorySubscription;

        public bool IsInitialized => _hubInitialized;

        public void ActivateHubManager()
        {
            InitializeTraversal();
            ApplyLookPitch = GameplayPlayerSettings.Instance.ExploreVerticalTilt;
            gameDate = GameplayGeneralSettings.Instance.StartingGameDate;

            _brain ??= Brain.Brain.Instance;

            if (!ValidateRequired(_brain, nameof(_brain)))
            {
                "Critical error: Brain not found.".LogWarning();
                return;
            }

            if (LoadingScreen == null)
            {
                LoadingScreen = FindFirstObjectByType<LoadingScreenController>();
            }

            if (dock == null)
            {
                dock = FindFirstObjectByType<Dock>();
            }

            if (shopsManager == null)
            {
                shopsManager = FindFirstObjectByType<ShopsManager>();
            }

            if (_brain.ltm != null && _brain.ltm.Initialized)
            {
                InitializeHubForCurrentDate();
            }
            else
            {
                if (!_longTermMemorySubscription)
                {
                    _brain.OnLongTermMemoryInitialized += HandleLongTermMemoryInitialized;
                    _longTermMemorySubscription = true;
                }
            }
        }

        private void HandleLongTermMemoryInitialized()
        {
            _brain.OnLongTermMemoryInitialized -= HandleLongTermMemoryInitialized;
            _longTermMemorySubscription = false;
            InitializeHubForCurrentDate();
        }

        private void InitializeTraversal()
        {
            if (NavMeshAgent != null)
            {
                NavMeshAgent.updateRotation = false;
                NavMeshAgent.updatePosition = true;
                NavMeshAgent.speed = MoveSpeed;
            }
        }

        private void InitializeHubForCurrentDate()
        {
            if (_hubInitialized)
            {
                return;
            }

            var ltm = _brain.ltm;
            if (ltm != null && ltm.Initialized)
            {
                var storedDate = ltm.GetGameDate();
                if (storedDate == GameDate.Default)
                {
                    // First load ever
                    gameDate = GameplayGeneralSettings.Instance.StartingGameDate;
                    ltm.SetGameDate(gameDate.year, (Month)(gameDate.month - 1), gameDate.day);
                    $"HubManager: No saved game date found, using starting date {gameDate.year}/{gameDate.month}/{gameDate.day}".LogInfo();
                }
                else
                {
                    gameDate = storedDate;
                }
            }

            // Ensure all hub state is deterministic for this day.
            HubDayStateStore.Initialize(_brain, gameDate);
            DeterministicRandom.Initialize(HubDayStateStore.Seed);

            // Choose weather before other systems consume the deterministic RNG, so the
            // saved weather stays the same across revisits to this day.
            if (!HubDayStateStore.HasWeather)
            {
                if (_sceneSkyboxSetter == null)
                {
                    _sceneSkyboxSetter = FindFirstObjectByType<SceneSkyboxSetter>();
                }

                if (
                    _sceneSkyboxSetter != null
                    && _sceneSkyboxSetter.PossibleWeatherTypes.Length > 0
                )
                {
                    int index = DeterministicRandom.Range(
                        0,
                        _sceneSkyboxSetter.PossibleWeatherTypes.Length
                    );
                    WeatherType weather = _sceneSkyboxSetter.PossibleWeatherTypes[index];
                    HubDayStateStore.SetWeather(_brain, weather);
                    _sceneSkyboxSetter.CurrentWeatherType = weather;
                    _sceneSkyboxSetter.SetSkybox(weather);
                }
            }

            var hasProcessed = HubDayStateStore.HasProcessedDailyUpdates;
            if (!hasProcessed)
            {
                if (dock != null)
                {
                    dock.UpdateDailyVoyageStatuses();
                    CheckShipsDocked();
                }

                if (shopsManager != null)
                {
                    CheckRareItems();
                }

                if (dock != null && shopsManager != null)
                {
                    HubDayStateStore.MarkDailyUpdatesProcessed(_brain);
                }
            }

            if (!Initialize())
            {
                return;
            }

            _hubInitialized = true;
            _brain.PublishHubDayStateInitialized();
        }

        public bool Initialize()
        {
            if (
                !ValidateRequired(
                    nameof(Initialize),
                    (_brain, nameof(_brain)),
                    (_brain?.charactersBrain, "_brain.charactersBrain"),
                    (_brain?.audioBrain, "_brain.audioBrain"),
                    (_brain?.saveFileBrain, "_brain.saveFileBrain")
                )
            )
            {
                return false;
            }

            if (!_hubEventsSubscribed)
            {
                _brain.OnGameDateChanged += HandleGameDateChanged;
                _brain.OnCharacterBirthdayThisWeek += HandleCharacterBirthdayThisWeek;
                _hubEventsSubscribed = true;
            }
            UpdateDateText();
            _brain.charactersBrain.CheckBirthdays();

            _brain.audioBrain.SetMusic(HubBackgroundMusic);

            pastShipDockedStatuses = LoadDockShipStatuses();

            if (HubDayStateStore.HasProcessedDailyUpdates && dock != null)
            {
                dock.EnforceCapacityOnLoad();
            }

            UpdateChapterNumberAndNameText(
                _brain.saveFileBrain.ActiveSaveFile.ChapterNumber,
                _brain.saveFileBrain.ActiveSaveFile.ChapterName
            );
            InvokeChapterHubEvents(_brain.saveFileBrain.ActiveSaveFile.ChapterNumber);
            SetInputMode(HubInputMode.Location);

            if (GameplayGeneralSettings.Instance.HubHasTeamLocations)
            {
                var discoveredLocations = FindObjectsByType<HubCharacterSpawnArea>(
                    FindObjectsSortMode.None
                );
                CharacterSpawnAreas = discoveredLocations;
                InitializeTeamLocations();
            }

            CacheSpawnPointHeights();

            if (ExploreChoice != null)
            {
                ExploreChoice.CanBeSelected = true;
            }

            if (BattlefieldsChoice != null)
            {
                BattlefieldsChoice.CanBeSelected = BattleChoiceUi != null;
            }

            if (EndDay != null)
            {
                RefreshEndDayAvailability();
            }
            if (Settings != null)
            {
                Settings.CanBeSelected = true;
            }

            BuildNavigableChoices();
            UpdateChoiceSelection();

            if (GeneralCamera == null || cameraPoints == null || cameraPoints.Length == 0)
            {
                return true;
            }

            int idx = DeterministicRandom.Range(0, cameraPoints.Length);
            Transform dest = cameraPoints[idx];
            GeneralCamera.transform.SetPositionAndRotation(dest.position, dest.rotation);
            return true;
        }

        private void InvokeChapterHubEvents(int currentChapter)
        {
            if (DoThingsAtChapters == null || DoThingsAtChapters.Length == 0)
            {
                return;
            }

            for (int i = 0; i < DoThingsAtChapters.Length; i++)
            {
                var entry = DoThingsAtChapters[i];
                if (entry.Chapter != currentChapter || entry.Event == null)
                {
                    continue;
                }

                entry.Event.Invoke();
            }
        }

        public void OnDestroy()
        {
            if (_brain != null)
            {
                _brain.OnGameDateChanged -= HandleGameDateChanged;
                _brain.OnCharacterBirthdayThisWeek -= HandleCharacterBirthdayThisWeek;
            }

            if (HubManager.Current == this)
            {
                HubManager.SetCurrent(null);
            }

            EndSettingsMenu();
        }

        #endregion
    }
}
