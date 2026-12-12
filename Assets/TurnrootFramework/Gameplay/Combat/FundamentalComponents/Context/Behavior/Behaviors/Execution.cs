namespace Turnroot.Gameplay.Combat.FundamentalComponents.Battles
{
    public partial class BattleContextAIHelper
    {
        #region Goal Execution


        /// <summary>
        /// Executes the chosen goal, performing movement and actions as needed.
        /// </summary>
        private void ExecuteGoal(AIGoal goal, BattleContext context)
        {
            var unit = context.Unit?.UnitInstance;
            if (unit == null)
            {
                LogVerbose("Goal execution skipped because no active unit is available.");
                return;
            }

            bool RequiresMovement() =>
                goal.Destination != null
                && goal.Destination.CoordinatesInt != unit.MapGridPosition;

            bool MoveIfRequired()
            {
                if (!RequiresMovement())
                {
                    return true;
                }

                var result = context.MoveUnitToPointInt(
                    unit,
                    goal.Destination.CoordinatesInt
                );
                if (!result.Success)
                {
                    LogVerbose($"Movement failed: {result.ErrorMessage}");
                    return false;
                }

                return true;
            }

            switch (goal.Type)
            {
                case AIGoal.GoalType.AttackEnemy:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    context.ExecuteCombatExchange(unit, goal.Target, goal.ChosenWeapon);
                    break;

                case AIGoal.GoalType.HealAlly:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    context.HealUnit(unit, goal.Target);
                    break;

                case AIGoal.GoalType.ProtectAlly:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    // TODO: Apply protective buff to target or attack enemies threatening them
                    break;

                case AIGoal.GoalType.KillEnemy:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    context.ExecuteCombatExchange(unit, goal.Target, goal.ChosenWeapon);
                    break;

                case AIGoal.GoalType.HealSelf:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    context.HealUnit(unit, unit);
                    break;

                case AIGoal.GoalType.GainPosition:
                case AIGoal.GoalType.DefensiveRetreat:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    break;

                case AIGoal.GoalType.CollectTreasure:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    // TODO: Implement treasure feature interaction and publish LastTurnCollectedTreasure.
                    LogVerbose("Treasure destination reached; feature interaction is not implemented.");
                    break;

                case AIGoal.GoalType.ExploreVillages:
                    if (!MoveIfRequired())
                    {
                        break;
                    }
                    // TODO: Implement village/feature interaction and battle-condition completion.
                    LogVerbose("Village destination reached; feature interaction is not implemented.");
                    break;

                case AIGoal.GoalType.HoldPosition:
                    break;
            }

            context.CompleteActiveUnitTurn();
        }

        #endregion
    }
}
