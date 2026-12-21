using Turnroot.Characters;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Brain.Components.Battle;
using Turnroot.Gameplay.Combat;
using Turnroot.Gameplay.Combat.FundamentalComponents.Battles;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Turnroot.UI.Components
{
    [RequireComponent(typeof(BattleContext))]
    public class BattleOverlayManager : MonoBehaviour
    {
        private Brain _brain;
        private GameObject _passiveSkillsOverlayInstance;
        private PassiveSkillOverlay _passiveSkillsOverlayComponent;
        private GameObject _terrainInfoOverlayInstance;
        private TerrainInfoOverlay _terrainInfoOverlayComponent;
        private CharacterInstance _currentUnit;
        private MapGridPoint _currentCursorPosition;

        private void Awake()
        {
            var toggle = UIInputActionDefaults.ToggleDetails;
            if (toggle != null)
            {
                toggle.performed += OnToggleDetailsPerformed;
            }
        }

        private bool _initialized = false;
        private bool _unitSelected = false;

        private void OnDestroy()
        {
            UnsubscribeFromBrain();
            var toggle = UIInputActionDefaults.ToggleDetails;
            if (toggle != null)
            {
                toggle.performed -= OnToggleDetailsPerformed;
            }
        }

        private bool _passiveSkillsExpanded = false;

        private void OnToggleDetailsPerformed(InputAction.CallbackContext ctx) => ToggleDetails();

        private void ToggleDetails()
        {
            _passiveSkillsExpanded = !_passiveSkillsExpanded;
            _passiveSkillsOverlayComponent?.ToggleDetails(_passiveSkillsExpanded);
        }

        public void Initialize()
        {
            // this is called from the PreTurnUi timeline signal, in battlesceneflow
            if (!_initialized)
            {
                var battleContext = GetComponent<BattleContext>();
                _brain = battleContext.Brain;
                SubscribeToBrain();
                _initialized = true;
                "BattleOverlayManager initialized and subscribed to brain events.".LogInfo();

                if (_passiveSkillsOverlayInstance != null)
                {
                    Destroy(_passiveSkillsOverlayInstance);
                    _passiveSkillsOverlayInstance = null;
                    _passiveSkillsOverlayComponent = null;
                }
                var settings = GamewideUiSettings.Instance;
                if (settings != null && settings.PassiveSkillOverlayPrefab != null)
                {
                    _passiveSkillsOverlayInstance = Instantiate(settings.PassiveSkillOverlayPrefab);
                    _passiveSkillsOverlayComponent =
                        _passiveSkillsOverlayInstance.GetComponent<PassiveSkillOverlay>();
                    _passiveSkillsOverlayInstance.SetActive(false);
                }
                "BattleOverlayManager: Passive skill overlay instantiated.".LogInfo();

                if (_terrainInfoOverlayInstance != null)
                {
                    Destroy(_terrainInfoOverlayInstance);
                    _terrainInfoOverlayInstance = null;
                    _terrainInfoOverlayComponent = null;
                }
                if (settings != null && settings.TerrainInfoOverlayPrefab != null)
                {
                    _terrainInfoOverlayInstance = Instantiate(settings.TerrainInfoOverlayPrefab);
                    _terrainInfoOverlayComponent =
                        _terrainInfoOverlayInstance.GetComponent<TerrainInfoOverlay>();
                    _terrainInfoOverlayInstance.SetActive(false);
                }
                "BattleOverlayManager: Terrain info overlay instantiated.".LogInfo();

                if (_brain?.cursorBrain != null && _brain.cursorBrain.IsCursorOnUnit(out var unit))
                {
                    ShowPassiveSkillsForUnit(unit);
                }

                // The cursor was placed before this subscribed, so show the terrain for its current tile now.
                var startPoint = _brain?.cursorBrain?.CursorPosition;
                if (startPoint != null)
                {
                    _currentCursorPosition = startPoint;
                    ShowTerrainInfoForGridPoint(startPoint);
                }
            }
        }

        private void SubscribeToBrain()
        {
            if (_brain == null)
            {
                return;
            }

            _brain.OnBattleStarted += HandleBattleStarted;
            _brain.OnBattleCompleted += HandleBattleEnded;
            _brain.OnCursorPositionChanged += HandleCursorPositionChanged;
            _brain.OnPlayerControlledUnitActivated += HandlePlayerControlledUnitActivated;
            _brain.OnPlayerUnitTurnStateChanged += HandlePlayerUnitTurnStateChanged;
            _brain.OnPlayerPhaseStarted += HandlePlayerPhaseStarted;
        }

        private void UnsubscribeFromBrain()
        {
            if (_brain == null)
            {
                return;
            }

            _brain.OnBattleStarted -= HandleBattleStarted;
            _brain.OnBattleCompleted -= HandleBattleEnded;
            _brain.OnCursorPositionChanged -= HandleCursorPositionChanged;
            _brain.OnPlayerControlledUnitActivated -= HandlePlayerControlledUnitActivated;
            _brain.OnPlayerUnitTurnStateChanged -= HandlePlayerUnitTurnStateChanged;
            _brain.OnPlayerPhaseStarted -= HandlePlayerPhaseStarted;
        }

        private void HandleBattleStarted()
        {
            _currentUnit = null;
            _unitSelected = false;
        }

        private void HandlePlayerPhaseStarted(CharacterInstance unit)
        {
            // Skills are evaluated when the player turn starts; if the overlay is already
            // showing a unit (e.g. from the camera-snap cursor move before evaluation ran)
            // force a refresh so the correct skill list appears.
            if (_currentUnit != null && _passiveSkillsOverlayInstance != null)
            {
                var stale = _currentUnit;
                _currentUnit = null;
                ShowPassiveSkillsForUnit(stale);
            }
        }

        private void HandleCursorPositionChanged(Vector2Int pos, MapGrid grid)
        {
            if (_terrainInfoOverlayComponent != null && !_terrainInfoOverlayComponent.IsVisible)
            {
                ShowTerrainInfoForGridPoint(grid.GetGridPoint(pos.x, pos.y));
            }
            _currentCursorPosition = grid.GetGridPoint(pos.x, pos.y);
            _terrainInfoOverlayComponent?.UpdateTerrainInfo(_currentCursorPosition);
            if (_unitSelected)
            {
                return;
            }

            if (_brain?.cursorBrain == null)
            {
                return;
            }

            if (_brain.cursorBrain.IsCursorOnUnit(out var unit))
            {
                ShowPassiveSkillsForUnit(unit);
            }
            else
            {
                HidePassiveSkillsOverlay();
            }
        }

        private void HandlePlayerControlledUnitActivated(CharacterInstance unit)
        {
            // Force refresh — skills may have been evaluated since the last time this unit was shown.
            _currentUnit = null;
            ShowPassiveSkillsForUnit(unit);
        }

        private void HandlePlayerUnitTurnStateChanged(PlayerTurnStates newState)
        {
            switch (newState)
            {
                case PlayerTurnStates.UnitSelected:
                case PlayerTurnStates.ChoosingDestination:
                case PlayerTurnStates.DestinationSelected:
                    _unitSelected = true;
                    break;

                case PlayerTurnStates.ExecutingMove:
                    HidePassiveSkillsOverlay();
                    HideTerrainInfoOverlay();
                    _unitSelected = false;
                    break;

                case PlayerTurnStates.UnitTurnEnded:
                case PlayerTurnStates.NoUnitSelected:
                    _unitSelected = false;
                    break;
            }
        }

        private void ShowPassiveSkillsForUnit(CharacterInstance unit)
        {
            if (unit == null)
            {
                return;
            }

            if (unit == _currentUnit)
            {
                return;
            }

            _currentUnit = unit;

            if (_passiveSkillsOverlayInstance == null)
            {
                return;
            }

            _passiveSkillsOverlayComponent?.ClearSkills();
            if (unit.ActivePassiveSkills != null)
            {
                foreach (var skill in unit.ActivePassiveSkills)
                {
                    _passiveSkillsOverlayComponent?.AddSkill(skill);
                }
            }

            UIFadeHelpers.ShowWithFade(_passiveSkillsOverlayInstance);
        }

        private void HidePassiveSkillsOverlay()
        {
            _currentUnit = null;
            if (_passiveSkillsOverlayInstance != null)
            {
                UIFadeHelpers.HideWithFade(_passiveSkillsOverlayInstance);
            }
        }

        private void ShowTerrainInfoForGridPoint(MapGridPoint point)
        {
            if (point == null)
            {
                return;
            }

            if (_terrainInfoOverlayInstance == null)
            {
                return;
            }

            _terrainInfoOverlayComponent?.UpdateTerrainInfo(point, _currentUnit);
            _terrainInfoOverlayComponent.IsVisible = true;
            UIFadeHelpers.ShowWithFade(_terrainInfoOverlayInstance);
        }

        private void HideTerrainInfoOverlay()
        {
            if (_terrainInfoOverlayComponent == null || !_terrainInfoOverlayComponent.IsVisible)
            {
                return;
            }
            _terrainInfoOverlayComponent.IsVisible = false;
            if (_terrainInfoOverlayInstance != null)
            {
                UIFadeHelpers.HideWithFade(_terrainInfoOverlayInstance);
            }
        }

        private void HandleBattleEnded(BattleExitType exitType)
        {
            if (_passiveSkillsOverlayInstance != null)
            {
                Destroy(_passiveSkillsOverlayInstance);
                _passiveSkillsOverlayInstance = null;
                _passiveSkillsOverlayComponent = null;
            }
            if (_terrainInfoOverlayInstance != null)
            {
                Destroy(_terrainInfoOverlayInstance);
                _terrainInfoOverlayInstance = null;
                _terrainInfoOverlayComponent = null;
            }
            _currentUnit = null;
        }
    }
}
