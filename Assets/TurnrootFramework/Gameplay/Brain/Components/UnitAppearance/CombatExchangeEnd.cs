using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Ends a combat exchange by clearing the Combat parameter when its state exits. Clearing it lets the
    /// base layer leave the combat substate. On the step-back state, the clear is skipped while a kill is
    /// pending, so the celebrate state can play before combat ends.
    /// </summary>
    public class CombatExchangeEnd : StateMachineBehaviour
    {
        private const string CombatParameter = "Combat";
        private const string KillsParameter = "UnitKills";

        [SerializeField] private bool _skipWhenKillPending;

        public override void OnStateExit(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (_skipWhenKillPending && animator.GetBool(KillsParameter)) return;
            animator.SetBool(CombatParameter, false);
        }
    }
}
