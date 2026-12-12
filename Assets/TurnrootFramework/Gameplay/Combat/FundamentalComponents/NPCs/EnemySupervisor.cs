using System;
using System.Collections.Generic;
using System.Linq;
using NaughtyAttributes;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Combat.FundamentalComponents.Battles.NPCs
{
    /// <summary>
    /// Controls when and where enemies spawn. Handles pre-battle setup for enemy units, such as setting their initial positions and stats, and
    /// mid-battle reinforcement
    /// </summary>
    [RequireComponent(typeof(BattleGameObject))]
    public partial class EnemySupervisor : MonoBehaviour
    {
        #region Configuration

        private bool _isSubscribedToUniqueEnemySpawnEvents;

        [HideInInspector]
        public BattleGameObject battleGameObject => GetComponent<BattleGameObject>();

        [InfoBox(
            "Generic enemies will have their stats, weapons, and classes changed at runtime, based on the battle conditions and player team. If you want an enemy to have a specific class or weapons, you MUST make them unique. Do not add unique enemies to this list!"
        )]
        public GenericEnemyPlacementContainer GenericEnemyStartingPlacements;

        [InfoBox(
            "Unique enemies will spawn exactly once, exactly as they are configured, with no changes to stats, weapons, or classes."
        )]
        public UniqueEnemyPlacementContainer UniqueEnemyStartingPlacements;

        [HideInInspector]
        public Dictionary<int, CharacterInstance> EnemyInstancesByStartingPlacement;

        [HideInInspector]
        public Dictionary<
            UniqueEnemyStartingPlacement,
            CharacterInstance
        > UniqueEnemyInstancesByStartingPlacement;

        [HideInInspector]
        public GameplayPlayerSettings.DifficultyLevel CurrentDifficulty;

        public PlayerTeamDetails Details;

        [
            InfoBox(
                "This should, generally speaking, slowly increase over the course of your game. At 1, enemies will be approximately the same level as the player team. At 2, they will be significantly stronger than the player team. Avoid large jumps unless you want a spike in difficulty for a particular battle. The number and details of enemies has an impact on difficulty, this multiplier is not the only factor in how challenging a battle is"
            ),
            Range(.9f, 1.6f)
        ]
        public float GenericEnemyDifficultyMultiplierForThisBattle = 1f;

        #endregion

        #region Player Team Details

        public PlayerTeamDetails ComputeCurrentPlayerTeamDetails(
            PlayerTeamRosterInstance CurrentPlayerTeamRosterInstance
        ) => ComputeCurrentPlayerTeamDetails(CurrentPlayerTeamRosterInstance?.Instances);

        #endregion

        #region Pre-Battle Enemy Initialization

        public OperationResult InitializePreBattleEnemies()
        {
            var failures = new List<string>();
            EnemyInstancesByStartingPlacement ??= new Dictionary<int, CharacterInstance>();
            UniqueEnemyInstancesByStartingPlacement =
                new Dictionary<UniqueEnemyStartingPlacement, CharacterInstance>();

            SpawnGenericEnemyPlacements(failures);
            SpawnUniqueEnemyPlacements(failures);

            return failures.Count == 0
                ? OperationResult.Successful()
                : OperationResult.Failure(string.Join("; ", failures));
        }

        private void SpawnGenericEnemyPlacements(List<string> failures)
        {
            var placements =
                GenericEnemyStartingPlacements?.placements
                ?? Array.Empty<GenericEnemyStartingPlacement>();
            for (int placementIndex = 0; placementIndex < placements.Length; placementIndex++)
            {
                var placement = placements[placementIndex];
                if (placement.Enemy == null)
                {
                    failures.Add("Generic enemy placement has no CharacterData assigned");
                    continue;
                }

                if (placement.MinimumDifficultyLevelToSpawn > CurrentDifficulty)
                {
                    continue;
                }

                if (placement.Enemy.IsUnique)
                {
                    $"Enemy {placement.Enemy.DisplayName} is unique but is included in the EnemySupervisor's GenericEnemyStartingPlacements. Skipping this placement.".LogWarning();
                    continue;
                }

                var createRes = EnsureAndSpawnEnemyInstance(placement, placementIndex);
                if (!createRes.Success)
                {
                    failures.Add(
                        createRes.ErrorMessage ?? $"Failed to create/spawn {placement.Enemy.name}"
                    );
                }
            }
        }

        private void SpawnUniqueEnemyPlacements(List<string> failures)
        {
            foreach (
                var placement in UniqueEnemyStartingPlacements?.placements
                    ?? Array.Empty<UniqueEnemyStartingPlacement>()
            )
            {
                if (
                    placement.Enemy == null
                    || placement.Enemy.IsUnique
                    || placement.MinimumDifficultyLevelToSpawn > CurrentDifficulty
                    || placement.SpawnOnlyOnEvent
                    || UniqueEnemyInstancesByStartingPlacement.Values.Any(instance =>
                        instance?.CharacterTemplate == placement.Enemy
                    )
                )
                {
                    $"Unique enemy {placement.Enemy.DisplayName} is not suitable for spawning. Skipping this placement.".LogWarning();
                    continue;
                }

                var createResult = EnsureAndSpawnUniqueEnemyInstance(placement);
                if (!createResult.Success)
                {
                    failures.Add(
                        createResult.ErrorMessage
                            ?? $"Failed to create/spawn unique enemy {placement.Enemy.name}"
                    );
                }
            }
        }

        public OperationResult SubscribeToUniqueEnemySpawnEvents()
        {
            if (_isSubscribedToUniqueEnemySpawnEvents)
            {
                return OperationResult.Successful();
            }

            battleGameObject.Brain.OnUniqueEnemySpawnRequested +=
                HandleUniqueEnemySpawnRequestedEvent;
            _isSubscribedToUniqueEnemySpawnEvents = true;
            return OperationResult.Successful();
        }

        public void UnsubscribeFromUniqueEnemySpawnEvents()
        {
            var brain = battleGameObject.Brain;
            if (brain != null)
            {
                brain.OnUniqueEnemySpawnRequested -= HandleUniqueEnemySpawnRequestedEvent;
            }
            _isSubscribedToUniqueEnemySpawnEvents = false;
        }

        private void HandleUniqueEnemySpawnRequestedEvent(string enemyName)
        {
            var result = HandleUniqueEnemySpawnRequested(enemyName);
            if (!result.Success)
            {
                $"Unique enemy spawn event failed: {result.ErrorMessage}".LogWarning();
            }
        }

        public OperationResult HandleUniqueEnemySpawnRequested(string enemyName)
        {
            if (string.IsNullOrWhiteSpace(enemyName))
            {
                return OperationResult.Failure("Unique enemy spawn event name is empty");
            }

            var failures = new List<string>();
            foreach (
                var placement in UniqueEnemyStartingPlacements?.placements
                    ?? Array.Empty<UniqueEnemyStartingPlacement>()
            )
            {
                if (
                    !placement.SpawnOnlyOnEvent
                    || placement.Enemy == null
                    || !placement.Enemy.IsUnique
                    || placement.MinimumDifficultyLevelToSpawn > CurrentDifficulty
                    || !MatchesUniqueEnemyName(placement.Enemy, enemyName)
                    || UniqueEnemyInstancesByStartingPlacement?.Values.Any(instance =>
                        instance?.CharacterTemplate == placement.Enemy
                    ) == true
                )
                {
                    continue;
                }

                var createResult = EnsureAndSpawnUniqueEnemyInstance(placement);
                if (!createResult.Success)
                {
                    failures.Add(
                        createResult.ErrorMessage
                            ?? $"Failed to create/spawn event enemy {placement.Enemy.name}"
                    );
                }
            }

            return failures.Count == 0
                ? OperationResult.Successful()
                : OperationResult.Failure(string.Join("; ", failures));
        }

        private static bool MatchesUniqueEnemyName(CharacterData enemy, string enemyName) =>
            string.Equals(enemy.DisplayName, enemyName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(enemy.FullName, enemyName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(enemy.name, enemyName, StringComparison.OrdinalIgnoreCase);
        #endregion

        #region Generic Enemy Scaling and Loadouts

        private int CalculateAdjustedLevel(CharacterInstance instance)
        {
            var teamLevels = Details.PlayerTeamLevels;
            bool hasTeam = teamLevels != null && teamLevels.Length > 0;
            var averagePlayerLevel = hasTeam
                ? (int)Math.Round(Enumerable.Average(teamLevels))
                : 1;
            var minPlayerLevel = hasTeam ? Enumerable.Min(teamLevels) : 1;

            var h = GameplayPlayerSettings.Instance.GameDifficulty switch
            {
                GameplayPlayerSettings.DifficultyLevel.Easy => 3f,
                GameplayPlayerSettings.DifficultyLevel.Normal => 4f,
                GameplayPlayerSettings.DifficultyLevel.Hard => 5f,
                GameplayPlayerSettings.DifficultyLevel.Extreme => 6f,
                _ => 1f,
            };
            var highest =
                (averagePlayerLevel * 10)
                + Math.Ceiling(h * (GenericEnemyDifficultyMultiplierForThisBattle * 10));

            highest = (int)Math.Round(highest / 10f);

            var lowest =
                (minPlayerLevel * 10)
                - Math.Ceiling((7f - h) * (GenericEnemyDifficultyMultiplierForThisBattle * 10));
            lowest = (int)Math.Round(lowest / 10f);
            if (lowest < 1)
            {
                lowest = 1;
            }

            // Load deterministic per-battle seed from LTM (fallback to instance-based hash if absent)
            int battleSeed = 0;
            try
            {
                var prep = battleGameObject.Brain.battleBrain.PreparationObject;
                var mapName = prep.MapGrid.MapName ?? "<unknown>";
                var battleKey =
                    prep != null ? $"{prep.name}.{mapName}" : battleGameObject?.name ?? mapName;
                battleSeed =
                    battleGameObject.Brain?.ltm?.RecallInt(LtmKeys.BattleSeedKey(battleKey)) ?? 0;
            }
            catch { }

            var salt = instance?.Id ?? instance?.CharacterTemplate?.name ?? "";
            var localSkew =
                GenericEnemyDifficultyMultiplierForThisBattle
                - 1f
                + DeterministicDouble(
                    GameplayGeneralSettings.Instance.GenericEnemySkewAdjustmentRange.x,
                    GameplayGeneralSettings.Instance.GenericEnemySkewAdjustmentRange.y,
                    battleSeed,
                    salt
                );

            return localSkew <= 0
                ? (int)DeterministicDouble((float)lowest, averagePlayerLevel, battleSeed, salt)
                : (int)DeterministicDouble(averagePlayerLevel, (float)highest, battleSeed, salt);
        }

        /// <summary>
        /// Levels, classes and equips a generic enemy. Must run before the unit is spawned so the
        /// model is built from the final class.
        /// </summary>
        private void ApplyGenericEnemyScaling(CharacterInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            var loadout = LevelUpAsNeeded(instance, CalculateAdjustedLevel(instance));
            EquipLoadout(loadout, instance);
            // Generic enemies are throwaway battle copies and must not be written to the save.
            instance.NeedsPersist = false;
        }

        private List<CharacterData.LoadoutEntry> LevelUpAsNeeded(
            CharacterInstance instance,
            int adjustedLevel
        )
        {
            CharacterClassData selected = null;
            ProgressionLevel tierUsed = ProgressionLevel.Starter;
            int bestReq = -1;
            var ladder = instance.CharacterTemplate.ProgressionLadder;
            foreach (ProgressionLevel tier in Enum.GetValues(typeof(ProgressionLevel)))
            {
                var candidate = ladder.GetClassForTier(tier);
                if (candidate == null)
                {
                    continue;
                }
                int req = candidate.Requirements?.MinimumLevelRequirement ?? 1;
                if (req <= adjustedLevel && req > bestReq)
                {
                    bestReq = req;
                    selected = candidate;
                    tierUsed = tier;
                }
            }

            if (selected == null)
            {
                $"EnemySupervisor: Generic enemy '{instance.CharacterTemplate.DisplayName}' has no usable class in its ProgressionLadder for level {adjustedLevel}. Generic enemies MUST have a ProgressionLadder with at least one class whose level requirement they meet.".LogError();
                return new List<CharacterData.LoadoutEntry>();
            }
            if (selected != null && selected != instance.CurrentClass?.ClassData)
            {
                var changeResult = instance.ChangeClass(
                    selected,
                    applyClassChangeBonuses: false,
                    bypassSelectionRules: true
                );
                if (!changeResult.Success)
                {
                    $"EnemySupervisor: Failed to apply {selected.name} to {instance.CharacterTemplate.DisplayName}: {changeResult.ErrorMessage}".LogError();
                    // Keep the loadout consistent with the class the unit actually has.
                    return new List<CharacterData.LoadoutEntry>();
                }
            }
            instance.CurrentProgressionTier = tierUsed;

            // level up to adjustedLevel (rolling growths each time)
            int delta = adjustedLevel - instance.CurrentLevel;
            for (int lev = 0; lev < delta; lev++)
            {
                instance.LevelUp();
            }

            return instance.CharacterTemplate.GetLoadoutForProgression(tierUsed);
        }

        private void EquipLoadout(
            List<CharacterData.LoadoutEntry> loadout,
            CharacterInstance instance
        )
        {
            if (loadout != null && loadout.Count > 0)
            {
                // Generic enemies' gear is entirely driven by the progression ladder, so drop whatever they carried before.
                var inventory = instance.InventoryInstance;
                if (inventory != null)
                {
                    foreach (var old in inventory.Items())
                    {
                        inventory.RemoveFromInventory(old);
                    }
                }

                foreach (var entry in loadout)
                {
                    if (entry.Item == null)
                    {
                        continue;
                    }

                    if (UnityEngine.Random.Range(0f, 100f) <= entry.Chance)
                    {
                        var itemInst = new Objects.ObjectItemInstance(entry.Item)
                        {
                            Stealable = entry.Stealable,
                        };
                        instance.InventoryInstance?.AddToInventory(itemInst);
                    }
                }
                instance.InventoryInstance.AutoEquipNextWeapon();
                instance.EnsureEquippedWeaponMatchesClass();
                instance.GetAvailableWeapons();
            }
        }

        #endregion
    }
}
