using System.Collections;
using System.Collections.Generic;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Combat.FundamentalComponents.Battles
{
    /// <summary>
    /// Partial class containing AI goal execution, tile computation, and goal selection logic for battle context.
    /// </summary>
    public partial class BattleContextAIHelper
    {
        public void PickTileAndAction()
        {
            ClearPotentialTargetsCache();
            try
            {
                PickTileAndActionCore();
            }
            finally
            {
                ClearPotentialTargetsCache();
            }
        }

        private void PickTileAndActionCore()
        {
            // 1. Ensure tiles are computed
            EnsureTilesAreComputed();

            // 2. Create pooled list with proper lifetime management
            using var goalsPooled = PooledList<AIGoal>.Get();
            var potentialGoals = goalsPooled.List;

            // 3. Populate goals
            ChooseEvaluations(potentialGoals);
            RemoveUnexecutableGoals(potentialGoals);
            MergeMovementIntoActionGoals(potentialGoals);

            // 4. Sort by utility

            if (potentialGoals.Count > 0)
            {
                potentialGoals.Sort((a, b) => b.UtilityScore.CompareTo(a.UtilityScore));
                LogGoalRanking("before formation bonus", potentialGoals);

                //5. Add formation bonus to team-oriented units
                ApplyFormationBonus(potentialGoals);
                potentialGoals.Sort((a, b) => b.UtilityScore.CompareTo(a.UtilityScore));
                LogGoalRanking("after formation bonus", potentialGoals);

                // 6. Choose and execute the best goal- choose (weighted) from top 3 randomly

                var chosenGoal = SelectWeightedGoal(potentialGoals);

                var battleBrain = _context.Brain?.battleBrain;
                if (battleBrain != null)
                {
                    if (_aiGoalCoroutine != null)
                    {
                        battleBrain.StopCoroutine(_aiGoalCoroutine);
                    }
                    _aiGoalCoroutine = battleBrain.StartCoroutine(
                        ExecuteChosenGoalRoutine(chosenGoal)
                    );
                }
                else
                {
                    ExecuteChosenGoal(chosenGoal);
                }
            }
            else
            {
                LogVerbose("No goals were generated; ending the unit turn.");
                _context.CompleteActiveUnitTurn();
            }
        }

        private void ApplyFormationBonus(List<AIGoal> potentialGoals)
        {
            if (modifiedBehaviorSettings.SoldierLoneWolf >= 0.5f)
            {
                return;
            }

            int nearbyAllies = _context.Participants.AdjacentUnits.GetAdjacentTrueAllyCount(
                _context
            );
            float formationBonus =
                (nearbyAllies * (2f - modifiedBehaviorSettings.SoldierLoneWolf))
                + 1f
                + modifiedBehaviorSettings.MindlessCunning;

            // Precompute current closest ally path-cost once per unit for efficiency
            var currentStart = _context.Unit.UnitInstance.UnitPositionToMapGridPoint(
                _context.Unit.UnitInstance.MapGridPosition,
                _context.MapGrid
            );
            float currentClosestAllyDist = PathfinderHelpers.TryFindClosestAllyPathCost(
                _context.MapGrid,
                _context.Unit.UnitInstance,
                currentStart,
                GetPotentialTargetsForCurrentUnit(BattleTargetIntent.Supportive),
                out float currentCost
            )
                ? currentCost
                : float.MaxValue;

            for (int i = 0; i < potentialGoals.Count; i++)
            {
                var goal = potentialGoals[i];

                if (goal.Type == AIGoal.GoalType.GainPosition && goal.Destination != null)
                {
                    var destStart = goal.Destination;
                    float destClosestAllyDist = PathfinderHelpers.TryFindClosestAllyPathCost(
                        _context.MapGrid,
                        _context.Unit.UnitInstance,
                        destStart,
                        GetPotentialTargetsForCurrentUnit(BattleTargetIntent.Supportive),
                        out float destCost
                    )
                        ? destCost
                        : float.MaxValue;

                    if (destClosestAllyDist > currentClosestAllyDist + 0.01f)
                    {
                        continue;
                    }
                }

                goal.UtilityScore += formationBonus;
                potentialGoals[i] = goal;
            }
        }

        private AIGoal SelectWeightedGoal(List<AIGoal> potentialGoals)
        {
            AIGoal chosenGoal;
            float roll = Random.Range(0f, 1f);
            chosenGoal =
                potentialGoals.Count == 1 ? potentialGoals[0]
                : potentialGoals.Count == 2
                    ? roll <= 0.9f ? potentialGoals[0]
                        : potentialGoals[1]
                : roll <= 0.85f ? potentialGoals[0]
                : roll <= 0.95f ? potentialGoals[1]
                : potentialGoals[2];

            return chosenGoal;
        }

        private void ExecuteChosenGoal(AIGoal chosenGoal)
        {
            LogChosenGoal(chosenGoal);
            ShowGoalPath(chosenGoal);
            ExecuteGoal(chosenGoal, _context);
        }

        private IEnumerator ExecuteChosenGoalRoutine(AIGoal chosenGoal)
        {
            var expectedUnit = _context.Unit?.UnitInstance;
            LogChosenGoal(chosenGoal);
            bool pathShown = ShowGoalPath(chosenGoal);
            if (pathShown)
            {
                float delay =
                    GameplayGeneralSettings.Instance?.EnemyMovementPreviewDelay ?? 0.5f;
                if (delay > 0f)
                {
                    yield return new WaitForSeconds(delay);
                }
            }

            if (
                expectedUnit == null
                || _context.Unit?.UnitInstance != expectedUnit
                || expectedUnit.IsDefeatedInCurrentBattle
            )
            {
                _context.Brain?.battleBrain?.BattleObject?.TileHighlighter?.ClearPathPreview();
                _aiGoalCoroutine = null;
                yield break;
            }

            ExecuteGoal(chosenGoal, _context);
            _aiGoalCoroutine = null;
        }

        private void LogChosenGoal(AIGoal g) =>
            LogVerbose(
                $"Selected {g.Type}; utility={g.UtilityScore:F2}; action={g.ActionToTake}; "
                    + $"tile={g.Destination?.CoordinatesInt}; target={g.Target?.Id ?? "none"}."
            );

        private void LogGoalRanking(string label, List<AIGoal> goals)
        {
            if (!BehaviorSettings.VerboseLogging)
            {
                return;
            }

            int displayed = Mathf.Min(goals.Count, 10);
            for (int i = 0; i < displayed; i++)
            {
                var goal = goals[i];
                LogVerbose(
                    $"Rank {i + 1}/{goals.Count} {label}: {goal.Type}, "
                        + $"utility={goal.UtilityScore:F2}, tile={goal.Destination?.CoordinatesInt}, "
                        + $"target={goal.Target?.Id ?? "none"}."
                );
            }
        }

        private bool ShowGoalPath(AIGoal goal)
        {
            var unit = _context.Unit?.UnitInstance;
            var tileHighlighter = _context.Brain?.battleBrain?.BattleObject?.TileHighlighter;
            if (
                unit == null
                || goal.Destination == null
                || tileHighlighter == null
            )
            {
                LogVerbose(
                    "Movement preview skipped because the active unit, destination, or tile highlighter was unavailable."
                );
                return false;
            }

            if (!_reusableMoveTiles.ContainsKey(goal.Destination))
            {
                LogVerbose(
                    $"Movement preview skipped because destination {goal.Destination.CoordinatesInt} is not in the reachable tile cache."
                );
                return false;
            }

            var start = unit.UnitPositionToMapGridPoint(unit.MapGridPosition, _context.MapGrid);
            if (start == null)
            {
                LogVerbose("Movement preview skipped because the unit start tile was unavailable.");
                return false;
            }

            var pathPoints = new AStarModified().GetPathThroughReachable(
                start,
                goal.Destination,
                _reusableMoveTiles
            );
            if (pathPoints == null || pathPoints.Count == 0)
            {
                LogVerbose("Movement preview skipped because no path was found.");
                return false;
            }

            var path = new List<Vector2Int> { start.CoordinatesInt };
            foreach (var point in pathPoints)
            {
                if (point.CoordinatesInt != start.CoordinatesInt)
                {
                    path.Add(point.CoordinatesInt);
                }
            }

            var displayMode =
                GameplayGeneralSettings.Instance?.ShowEnemyMovementPath
                ?? EnemyMovementPathDisplay.FullPath;

            switch (displayMode)
            {
                case EnemyMovementPathDisplay.FullPath:
                    tileHighlighter.HighlightPath(path);
                    LogVerbose(
                        $"Showing movement path with {Mathf.Max(0, path.Count - 1)} step(s)."
                    );
                    return true;

                case EnemyMovementPathDisplay.DestinationOnly:
                    // TODO: Add destination-only enemy path preview.
                    tileHighlighter.HighlightPath(path);
                    LogVerbose("Destination-only preview is not implemented; showing full path.");
                    return true;

                case EnemyMovementPathDisplay.None:
                    // TODO: Add an explicit no-preview indicator/timing behavior if desired.
                    tileHighlighter.ClearPathPreview();
                    LogVerbose("Enemy movement path preview is disabled.");
                    return false;

                default:
                    return false;
            }
        }

        private void RemoveUnexecutableGoals(List<AIGoal> goals)
        {
            var unit = _context.Unit?.UnitInstance;
            if (unit == null)
            {
                goals.Clear();
                return;
            }

            for (int i = goals.Count - 1; i >= 0; i--)
            {
                var goal = goals[i];
                bool requiresMove =
                    goal.Destination != null
                    && goal.Destination.CoordinatesInt != unit.MapGridPosition;
                bool isActionDisabled =
                    goal.ActionToTake == AIGoal.Action.Attack && !CanAttack;
                bool missingTarget =
                    goal.Target == null
                    && goal.Type
                        is AIGoal.GoalType.AttackEnemy
                            or AIGoal.GoalType.KillEnemy
                            or AIGoal.GoalType.HealAlly;

                if (
                    (goal.Destination == null && goal.Type != AIGoal.GoalType.HoldPosition)
                    || (requiresMove && !CanMove)
                    || isActionDisabled
                    || missingTarget
                )
                {
                    goals.RemoveAt(i);
                }
            }
        }

        private void MergeMovementIntoActionGoals(List<AIGoal> goals)
        {
            for (int i = goals.Count - 1; i >= 0; i--)
            {
                var movementGoal = goals[i];
                if (
                    movementGoal.Type != AIGoal.GoalType.GainPosition
                    || movementGoal.Destination == null
                )
                {
                    continue;
                }

                int actionIndex = -1;
                for (int j = 0; j < goals.Count; j++)
                {
                    var candidate = goals[j];
                    if (
                        candidate.Destination?.CoordinatesInt
                            == movementGoal.Destination.CoordinatesInt
                        && candidate.Type
                            is AIGoal.GoalType.AttackEnemy
                                or AIGoal.GoalType.KillEnemy
                                or AIGoal.GoalType.HealAlly
                    )
                    {
                        actionIndex = j;
                        break;
                    }
                }

                if (actionIndex < 0)
                {
                    continue;
                }

                var actionGoal = goals[actionIndex];
                actionGoal.UtilityScore = Mathf.Max(
                    actionGoal.UtilityScore,
                    movementGoal.UtilityScore
                );
                goals[actionIndex] = actionGoal;
                goals.RemoveAt(i);

                LogVerbose(
                    $"Merged movement into {actionGoal.Type} at "
                        + $"{movementGoal.Destination.CoordinatesInt}; "
                        + $"combined utility={actionGoal.UtilityScore:F2}."
                );
            }
        }

        private void EnsureTilesAreComputed()
        {
            string activeUnitId = _context.Unit?.UnitInstance?.Id;
            bool activeUnitChanged =
                !string.IsNullOrEmpty(activeUnitId)
                && activeUnitId != _tilesCachedForUnitId;

            if (!CanHeal)
            {
                if (
                    _reusableMoveTiles.Count == 0
                    || activeUnitChanged
                    || HasMovedSinceLastTurn
                )
                {
                    _reusableMoveTiles.Clear();
                    _reusableAttackTiles.Clear();

                    GetTilesForAINonAlloc(
                        _context.Unit.UnitInstance.UnitPositionToMapGridPoint(
                            _context.Unit.UnitInstance.MapGridPosition,
                            _context.MapGrid
                        ),
                        _reusableMoveTiles,
                        _reusableAttackTiles
                    );
                }
            }
            else
            {
                if (
                    _reusableMoveTiles.Count == 0
                    || activeUnitChanged
                    || _reusableHealTiles.Count == 0
                    || HasMovedSinceLastTurn
                )
                {
                    ClearReusableTileLists(true);

                    GetTilesForAIWithHealNonAlloc(
                        _context.Unit.UnitInstance.UnitPositionToMapGridPoint(
                            _context.Unit.UnitInstance.MapGridPosition,
                            _context.MapGrid
                        ),
                        _reusableMoveTiles,
                        _reusableAttackTiles,
                        _reusableHealTiles
                    );
                }
            }

            _tilesCachedForUnitId = activeUnitId;
        }

        private void ClearReusableTileLists(bool includeHeal = false)
        {
            _reusableMoveTiles.Clear();
            _reusableAttackTiles.Clear();
            if (includeHeal)
            {
                _reusableHealTiles.Clear();
            }
        }
    }
}
