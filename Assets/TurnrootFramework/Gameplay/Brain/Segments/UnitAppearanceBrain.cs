using System.Collections.Generic;
using Turnroot.Characters;
using Turnroot.Gameplay.Brain.Events;
using Turnroot.Gameplay.Combat;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Manages visual representations and 3D models of units in battle, including movement animations and equipment changes.
    /// </summary>
    public partial class UnitAppearanceBrain : BrainComponent
    {
        internal void LogWarning(string message) => $"UnitAppearanceBrain: {message}".LogWarning();

        internal void LogError(string message) => $"UnitAppearanceBrain: {message}".LogError();

        private GameplayGeneralSettings _settings;
        private Dictionary<string, GameObject> _mountModels = new();

        protected override void Awake()
        {
            base.Awake();
            _settings = GameplayGeneralSettings.Instance;
        }

        protected override void SubscribeToBrainEvents()
        {
            Brain.OnBattleObjectSet += HandleBattleObjectSet;
            Brain.OnCharacterMoveStarted += HandleCharacterMoveStarted;
            Brain.OnSwapLogicCompleted += HandleSwapLogicCompleted;
            Brain.OnItemEquipped += HandleItemEquipped;
            Brain.OnItemUnequipped += HandleItemUnequipped;
            Brain.OnCharacterClassChanged += HandleCharacterClassChanged;

            // Subscribe to unit spawn events so visuals are created reactively when the authoritative
            // spawn (SpawnCommand) publishes a UnitSpawnedEvent.
            Brain.Subscribe<UnitSpawnedEvent>(HandleUnitSpawnedEvent);

            // Keep _modelPositions in sync when units are swapped during pre-battle positioning.
            Brain.Subscribe<ModelSwappedEvent>(HandleModelSwappedEvent);

            if (Brain.battleBrain.BattleObject != null)
            {
                HandleBattleObjectSet(Brain.battleBrain.BattleObject);
            }

            Brain.OnBattleUnitMounts += HandleBattleUnitMounts;
            Brain.OnBattleUnitDismounts += HandleBattleUnitDismounts;
        }

        protected override void UnsubscribeFromBrainEvents()
        {
            if (Brain != null)
            {
                Brain.OnBattleObjectSet -= HandleBattleObjectSet;
                Brain.OnCharacterMoveStarted -= HandleCharacterMoveStarted;
                Brain.OnSwapLogicCompleted -= HandleSwapLogicCompleted;
                Brain.OnItemEquipped -= HandleItemEquipped;
                Brain.OnItemUnequipped -= HandleItemUnequipped;
                Brain.OnCharacterClassChanged -= HandleCharacterClassChanged;
                Brain.Unsubscribe<UnitSpawnedEvent>(HandleUnitSpawnedEvent);
                Brain.Unsubscribe<ModelSwappedEvent>(HandleModelSwappedEvent);
                Brain.OnBattleUnitMounts -= HandleBattleUnitMounts;
                Brain.OnBattleUnitDismounts -= HandleBattleUnitDismounts;
            }
        }

        private void HandleBattleObjectSet(BattleGameObject battleObject) { }

        /// <summary>
        /// Keeps model tracking in sync after a pre-battle unit swap.
        /// </summary>
        private void HandleModelSwappedEvent(ModelSwappedEvent ev)
        {
            if (ev == null)
            {
                return;
            }

            // Delegate to BattlePreparationObject for all model tracking
            var prep = Brain.battleBrain.PreparationObject;
            if (prep != null)
            {
                var result = prep.SwapModelPositions(ev.PosA, ev.PosB);
                if (!result.Success)
                {
                    $"HandleModelSwappedEvent: Failed to swap model positions: {result.ErrorMessage}".LogWarning();
                }
            }
        }

        private Vector3 GetWorldPosition(Vector2Int pos, bool prebattle)
        {
            // Always use PreparationObject.MapGrid since it works correctly
            // BattleObject.MapGrid might not be initialized the same way
            var mapGrid =
                _brain.battleBrain.PreparationObject?.MapGrid
                ?? _brain.battleBrain.BattleObject.MapGrid;
            return mapGrid.GetTerrainAdjustedWorldPosition(pos);
        }

        private void ClearAllModels()
        {
            var allUnits = Brain.gamewideContextBrain.GetAllActiveInstances();
            if (allUnits != null)
            {
                foreach (var unit in allUnits)
                {
                    if (unit != null)
                    {
                        ClearWeaponFromUnit(unit);
                        ClearMountFromUnit(unit);
                    }
                }
            }
            // Note: ClearMountFromUnit already destroys mounts and removes them from _mountModels

            var prep = Brain.battleBrain.PreparationObject;
            if (prep != null)
            {
                foreach (var (position, model, unitId) in prep.GetAllModels())
                {
                    if (model != null)
                    {
                        model.SetActive(false);
                        Destroy(model);
                    }
                }
                // Clear all tracking in BattlePreparationObject
                prep.ClearAllModelTracking();
            }

            // Clear mount models
            _mountModels.Clear();
        }

        private void HandleItemEquipped(
            CharacterInstance character,
            Objects.ObjectItemInstance item
        )
        {
            if (item.Template.IsEquippable == true)
            {
                if (item.Template.Subtype == Objects.Components.ObjectSubtype.Weapon)
                {
                    var result = UpdateUnitWeapon(character);
                    if (!result.Success)
                    {
                        // Non-critical failure to update visuals — informational only.
                        $"Failed to update weapon for {character?.CharacterTemplate?.DisplayName}: {result.ErrorMessage}".LogInfo();
                    }
                }
                else if (item.Template.Subtype == Objects.Components.ObjectSubtype.Shield)
                {
                    var result = UpdateUnitShield(character);
                    if (!result.Success)
                    {
                        // Non-critical failure to update visuals — informational only.
                        $"Failed to update shield for {character?.CharacterTemplate?.DisplayName}: {result.ErrorMessage}".LogInfo();
                    }
                }
            }
        }

        private void HandleItemUnequipped(
            CharacterInstance character,
            Objects.ObjectItemInstance item
        )
        {
            if (item.Template.IsEquippable == true)
            {
                if (item.Template.Subtype == Objects.Components.ObjectSubtype.Weapon)
                {
                    var result = UpdateUnitWeapon(character);
                    if (!result.Success)
                    {
                        // Non-critical failure to update visuals — informational only.
                        $"Failed to update weapon for {character?.CharacterTemplate?.DisplayName}: {result.ErrorMessage}".LogInfo();
                    }
                }
                else if (item.Template.Subtype == Objects.Components.ObjectSubtype.Shield)
                {
                    var result = UpdateUnitShield(character);
                    if (!result.Success)
                    {
                        // Non-critical failure to update visuals — informational only.
                        $"Failed to update shield for {character?.CharacterTemplate?.DisplayName}: {result.ErrorMessage}".LogInfo();
                    }
                }
            }
        }

        private void HandleUnitSpawnedEvent(UnitSpawnedEvent evt)
        {
            // When an authoritative spawn occurs (SpawnCommand), create or move visuals to match.
            if (evt == null || evt.Unit == null)
            {
                return;
            }

            // Create or move model for the spawned unit
            SpawnUnitAtPosition(evt.Unit, evt.SpawnPosition, prebattle: false);
        }
    }
}
