using System.Linq;
using Turnroot.Characters;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Partial class handling persistent player roster management and character persistence.
    /// </summary>
    public partial class GamewideContextBrain
    {
        #region Persistent Player Roster Management
        public PlayerTeamRoster CreateOrRecallGamewidePersistentPlayerRoster()
        {
            if (GamewidePersistentPlayerRoster == null)
            {
                TryLoadAndRecallPersistentPlayerRoster();

                if (GamewidePersistentPlayerRoster == null)
                {
                    // Fallback: create a runtime empty roster for non-battle contexts
                    "GamewideContextBrain: PersistentPlayerRoster.asset not found; creating runtime fallback roster".LogWarning();
                    GamewidePersistentPlayerRoster =
                        ScriptableObject.CreateInstance<PlayerTeamRoster>();
                    GamewidePersistentPlayerRoster.Id = System.Guid.NewGuid().ToString("N");
                }
            }

            if (_rosterPersistence?.HasPlayerRosterInLTM(GamewidePersistentPlayerRoster) == true)
            {
                var instance = _rosterManager?.RecallPlayerTeamRoster(
                    GamewidePersistentPlayerRoster
                );
                // Cache the recalled instance so GetOrCreatePlayerTeamRoster can find it
                if (instance != null)
                {
                    string cacheKey = GamewidePersistentPlayerRoster.Id;
                    _activePlayerTeamRosters[cacheKey] = instance;
                }
            }
            else
            {
                // No saved data yet — create a fresh runtime instance so systems like SpawnAvatarModel
                // can find the player roster without triggering a misleading "roster is NULL" log.
                var freshResult = _rosterManager?.InstantiatePlayerTeamRoster(
                    GamewidePersistentPlayerRoster
                );
                if (
                    freshResult.HasValue
                    && freshResult.Value.Success
                    && freshResult.Value.Value != null
                )
                {
                    _activePlayerTeamRosters[GamewidePersistentPlayerRoster.Id] = freshResult
                        .Value
                        .Value;
                }
            }

            return GamewidePersistentPlayerRoster;
        }

        private void TryLoadAndRecallPersistentPlayerRoster()
        {
            var persistent = Roster.PersistentPlayerRoster.Instance;
            if (persistent == null)
            {
                return;
            }

            GamewidePersistentPlayerRoster = persistent.PlayerRoster;

            if (GamewidePersistentPlayerRoster == null)
            {
                "GamewideContextBrain: PersistentPlayerRoster.asset has no PlayerRoster assigned".LogWarning();
                return;
            }

            var key = GamewideContextBrainHelpers.BuildRosterLedgerKey(
                GamewidePersistentPlayerRoster.Id
            );
            var encoded = _ltm.Recall(key);

            if (!string.IsNullOrEmpty(encoded))
            {
                var decode =
                    GamewideContextBrainHelpers.DecodeInstanceFromString<PlayerRosterSaveData>(
                        this,
                        encoded
                    );
                if (decode.Success && decode.Value != null)
                {
                    var runtimeInstanceResult = _rosterManager.InstantiatePlayerTeamRoster(
                        GamewidePersistentPlayerRoster
                    );
                    if (runtimeInstanceResult.Success == true)
                    {
                        // Cache the loaded instance
                        string cacheKey = GamewidePersistentPlayerRoster.Id;
                        _activePlayerTeamRosters[cacheKey] = runtimeInstanceResult.Value;

                        if (decode.Value.LastSavedBattleTurn > 1)
                        {
                            runtimeInstanceResult.Value.ApplyDecodedPlacements(
                                decode.Value.Placements
                            );
                        }
                        else
                        {
                            "GamewideContextBrain: Skipping persisted placements because saved roster is first-turn or empty; using current pre-battle placements".LogInfo();
                        }
                    }
                }
            }
            else
            {
                // No saved data in LTM - create fresh instance and cache it
                var freshInstance = _rosterManager.InstantiatePlayerTeamRoster(
                    GamewidePersistentPlayerRoster
                );
                if (freshInstance.Success && freshInstance.Value != null)
                {
                    string cacheKey = GamewidePersistentPlayerRoster.Id;
                    _activePlayerTeamRosters[cacheKey] = freshInstance.Value;
                }
            }
        }

        private int _currentBattleTurn = 0;

        private void HandleBattleRoundStarted() =>
            _currentBattleTurn = Brain.battleBrain.CurrentTurnNumber;

        private void HandleSavePlayerRosterRequested() =>
            SavePlayerRoster(Brain.battleBrain.CurrentTurnNumber);

        private void HandleSavePlayerRosterRequestedWithTurn(int lastSavedBattleTurn) =>
            SavePlayerRoster(lastSavedBattleTurn);

        public void SavePlayerRoster(int lastSavedBattleTurn)
        {
            if (GamewidePersistentPlayerRoster == null)
            {
                "GamewideContextBrain: No persistent player roster to save".LogWarning();
                return;
            }

            var runtimeInstance = _rosterManager?.GetPersistentPlayerRosterInstance();
            if (runtimeInstance == null)
            {
                "GamewideContextBrain: No runtime instance available to save".LogWarning();
                return;
            }

            var saveData = new PlayerRosterSaveData
            {
                RosterId = GamewidePersistentPlayerRoster.Id,
                Placements = runtimeInstance.GetPlacements(),
                CharacterInstances = runtimeInstance.Instances.ToArray(),
                LastSavedBattleTurn = lastSavedBattleTurn,
            };

            var encode = GamewideContextBrainHelpers.EncodeInstanceToString(this, saveData);
            if (!encode.Success)
            {
                $"GamewideContextBrain: Failed to encode player roster: {encode.Error}".LogError();
                return;
            }

            var key = GamewideContextBrainHelpers.BuildRosterLedgerKey(
                GamewidePersistentPlayerRoster.Id
            );
            _ltm.Remember(key, encode.Value);
            _rosterPersistence.RegisterPlayerRoster(GamewidePersistentPlayerRoster);
        }

        public int GetSavedPlayerRosterLastBattleTurn()
        {
            var key = GamewideContextBrainHelpers.BuildRosterLedgerKey(
                GamewidePersistentPlayerRoster.Id
            );
            var encoded = _ltm.Recall(key);
            if (string.IsNullOrEmpty(encoded))
            {
                return 0;
            }

            var decode = GamewideContextBrainHelpers.DecodeInstanceFromString<PlayerRosterSaveData>(
                this,
                encoded
            );
            return decode.Success && decode.Value != null ? decode.Value.LastSavedBattleTurn : 0;
        }

        public CharacterInstance RecallCharacter(CharacterData template) =>
            _characterPersistence.RecallCharacter(template);

        public void PersistCharacter(CharacterInstance instance, bool updateIndex = false) =>
            _characterPersistence.SaveCharacter(instance, updateIndex);

        public bool PersistIfNeeded(CharacterInstance instance, bool updateIndex = false)
        {
            if (instance == null || !instance.NeedsPersist)
            {
                return false;
            }

            PersistCharacter(instance, updateIndex);
            instance.NeedsPersist = false;
            $"GamewideContextBrain: Persisted repaired character {instance.Id}".LogInfo();
            return true;
        }
        #endregion
    }
}
