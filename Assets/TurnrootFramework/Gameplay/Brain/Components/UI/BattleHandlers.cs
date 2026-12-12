using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain.Segments
{
    /// <summary>
    /// Partial class containing battle UI event handlers and setup logic.
    /// </summary>
    public partial class UiBrain : BrainComponent
    {
        public void HandleBattleUi() => "UiBrain: Handling battle UI setup".LogInfo();

        public bool HandleWithdrawClick() =>
            Brain?.battleBrain != null && Brain.battleBrain.WithdrawBattle();
    }
}
