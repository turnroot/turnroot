using TMPro;
using Turnroot.Gameplay.Brain;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.UI.Components
{
    /// <summary>
    /// Defines the different phases of a battle turn (player, enemy, or third party).
    /// </summary>
    public enum BattlePreTurnPhase
    {
        PlayerTurn,
        EnemyTurn,
        ThirdPartyTurn,
    }

    /// <summary>
    /// Displays and manages the turn indicator UI showing which faction's turn it is in battle.
    /// </summary>
    [RequireComponent(typeof(PreparationObjectResolver))]
    public class BattlePreTurn : MonoBehaviour
    {
        public TextMeshProUGUI TurnText;
        private int TurnNumber;
        private BattlePreTurnPhase Phase;

        [HideInInspector]
        public BattleBrain battleBrain;

        public GameObject[] onlyForFirstTurn;

        private void OnEnable()
        {
            if (battleBrain?.Brain != null)
            {
                // Subscribe to PHASE changes, not individual unit turns
                battleBrain.Brain.OnPlayerPhaseStarted += HandlePlayerPhaseStarted;
                battleBrain.Brain.OnEnemyPhaseStarted += HandleEnemyPhaseStarted;
                battleBrain.Brain.OnThirdPartyPhaseStarted += HandleThirdPartyPhaseStarted;
                battleBrain.Brain.OnBattleRoundStarted += HandleBattleRoundStarted;
            }
        }

        private void OnDisable()
        {
            if (battleBrain?.Brain != null)
            {
                battleBrain.Brain.OnPlayerPhaseStarted -= HandlePlayerPhaseStarted;
                battleBrain.Brain.OnEnemyPhaseStarted -= HandleEnemyPhaseStarted;
                battleBrain.Brain.OnThirdPartyPhaseStarted -= HandleThirdPartyPhaseStarted;
                battleBrain.Brain.OnBattleRoundStarted -= HandleBattleRoundStarted;
            }
        }

        private void HandlePlayerPhaseStarted(Characters.CharacterInstance _)
        {
            // The player phase event includes its first active unit; only update on phase changes.
            if (Phase != BattlePreTurnPhase.PlayerTurn)
            {
                Phase = BattlePreTurnPhase.PlayerTurn;
                UpdateTurnText();
            }
        }

        private void HandleEnemyPhaseStarted()
        {
            Phase = BattlePreTurnPhase.EnemyTurn;
            UpdateTurnText();
        }

        private void HandleThirdPartyPhaseStarted()
        {
            Phase = BattlePreTurnPhase.ThirdPartyTurn;
            UpdateTurnText();
        }

        private void HandleBattleRoundStarted()
        {
            TurnNumber++;
            if (onlyForFirstTurn != null)
            {
                foreach (var obj in onlyForFirstTurn)
                {
                    obj.SetActive(TurnNumber == 1);
                }
            }
        }

        public void Initialize(BattleBrain brain)
        {
            battleBrain = brain;
            TurnNumber = 1; // Start at turn 1, not 0
            Phase = BattlePreTurnPhase.PlayerTurn;
            UpdateTurnText();
        }

        public string GetTurnDescription()
        {
            return Phase switch
            {
                BattlePreTurnPhase.PlayerTurn => $"Player Turn {TurnNumber}",
                BattlePreTurnPhase.EnemyTurn => $"Enemy Turn {TurnNumber}",
                BattlePreTurnPhase.ThirdPartyTurn => $"Third Party Turn {TurnNumber}",
                _ => $"Turn {TurnNumber}",
            };
        }

        public void UpdateTurnText()
        {
            if (TurnText != null)
            {
                TurnText.text = GetTurnDescription();
            }
            else
            {
                "BattlePreTurn: TurnText component is not assigned.".LogWarning();
            }
        }
    }
}
