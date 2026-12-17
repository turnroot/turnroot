using Turnroot.Gameplay.Maps;

namespace Turnroot.Gameplay.Combat.FundamentalComponents.Battles
{
    public partial class BattleContextAIHelper
    {
        private bool IsAttackable(MapGridPoint gp) =>
            gp != null && _reusableAttackTiles.ContainsKey(gp);

        private bool IsHealable(MapGridPoint gp) =>
            gp != null && _reusableHealTiles.ContainsKey(gp);

        private MapGridPoint DestinationFromTargetGridPoint(MapGridPoint targetGridPoint)
        {
            if (targetGridPoint == null)
            {
                return null;
            }

            var unit = _context.Unit?.UnitInstance;
            if (unit == null)
            {
                return null;
            }

            var current = unit.UnitPositionToMapGridPoint(unit.MapGridPosition, _context.MapGrid);
            if (
                IsAttackable(targetGridPoint)
                || IsHealable(targetGridPoint)
                || _reusableMoveTiles.Count == 0
            )
            {
                return current;
            }

            MapGridPoint best = current;
            float bestDistance = current != null
                ? (current.Coordinates() - targetGridPoint.Coordinates()).sqrMagnitude
                : float.MaxValue;
            foreach (var reachable in _reusableMoveTiles.Keys)
            {
                if (
                    reachable == null
                    || (reachable.CurrentInstance != null
                        && reachable.CurrentInstance != unit)
                )
                {
                    continue;
                }

                float distance = (
                    reachable.Coordinates() - targetGridPoint.Coordinates()
                ).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = reachable;
                }
            }

            return best;
        }
    }
}
