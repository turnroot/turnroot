using Turnroot.Gameplay.Combat.FundamentalComponents.Battles;
using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain
{
    public partial class BattleBrain : BrainComponent
    {
        #region Turn Management

        public void AdvanceBattleUnitOrPhase()
        {
            if (!turnRotisserie.AdvanceToNextUnitOrPhase())
            {
                "BattleBrain: Failed to advance to the next unit or faction phase!".LogError();
            }
        }

        #endregion
    }
}