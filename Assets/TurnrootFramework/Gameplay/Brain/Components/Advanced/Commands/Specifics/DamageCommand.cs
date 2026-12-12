using Turnroot.Characters;
using Turnroot.Gameplay.Combat.FundamentalComponents.Battles;
using Turnroot.Utilities;

namespace Turnroot.Gameplay.Brain.Commands
{
    /// <summary>
    /// Command to deal damage to a unit.
    /// </summary>
    public class DamageCommand : CommandBase
    {
        public string AttackerId { get; }
        public string TargetId { get; }
        public int Damage { get; }

        public DamageCommand(string attackerId, string targetId, int damage, int turn)
            : base(turn)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            Damage = damage;
        }

        public override bool Execute(BattleContext context)
        {
            var target = FindUnit(context, TargetId);
            if (target == null)
            {
                return false;
            }

            var health = target.GetBoundedStat(Characters.Stats.BoundedStatType.Health);
            if (!ValidationHelper.ValidateNotNull(health, nameof(health)))
            {
                return false;
            }

            UndoState[UndoStateKeys.PrevHP] = health.Current;
            UndoState[UndoStateKeys.WasDefeated] = target.IsDefeatedInCurrentBattle;

            health.SetCurrent(health.Current - Damage);

            var attacker = FindUnit(context, AttackerId);

            // Track last attacked target on the attacker for this battle
            if (attacker != null)
            {
                // Save previous value for undo
                UndoState[UndoStateKeys.PrevLastTarget] = attacker.LastAttackedTarget;
                attacker.LastAttackedTarget = target;
            }

            // Track last attacker per target in the BattleContext
            if (ValidationHelper.ValidateNotNull(context, nameof(context)))
            {
                UndoState[UndoStateKeys.PrevLastAttackerOfTarget] = context.GetLastAttacker(target);
                // Also save and set target's own LastAttacker field for convenience
                UndoState[UndoStateKeys.PrevTargetLastAttacker] = target.LastAttacker;
                // Use BattleBrain wrapper to ensure events are published and context mapping updated
                context
                    .Brain.GetComponent<BattleBrain>()
                    ?.SetLastAttacker(context, target, attacker);
            }

            context.Brain.Publish(
                new Events.UnitDamagedEvent(target, attacker, Damage, (int)health.Current)
            );

            if (health.Current <= 0 && !target.IsDefeatedInCurrentBattle)
            {
                target.IsDefeatedInCurrentBattle = true;
                if (attacker != null)
                {
                    context.Brain.charactersBrain?.RecordKill(attacker);
                }
                context.Brain.Publish(new Events.UnitDefeatedEvent(target, attacker));
                context.Brain.PublishUnitDefeated(target);
            }

            return true;
        }

        public override bool Undo(BattleContext context)
        {
            var target = FindUnit(context, TargetId);
            if (target == null)
            {
                return false;
            }

            var health = target.GetBoundedStat(Characters.Stats.BoundedStatType.Health);
            if (health == null || !UndoState.TryGetValue(UndoStateKeys.PrevHP, out var prev))
            {
                return false;
            }

            bool wasDefeatedBeforeUndo = target.IsDefeatedInCurrentBattle;
            health.SetCurrent((float)prev);
            target.IsDefeatedInCurrentBattle = (bool)UndoState[UndoStateKeys.WasDefeated];
            if (
                wasDefeatedBeforeUndo
                && !target.IsDefeatedInCurrentBattle
                && context?.MapGrid != null
            )
            {
                var point = target.UnitPositionToMapGridPoint(
                    target.MapGridPosition,
                    context.MapGrid
                );
                if (point != null)
                {
                    context.MapGrid.SetOccupied(point, target);
                    context.InvalidateAllTileCaches();
                }
            }
            // TODO: Undo progression mutations (kill count, kill flag, EXP, weapon rank,
            // and mastery progress) atomically if combat command history supports rewind.

            // Restore previous LastAttackedTarget on the attacker if present
            var attacker = FindUnit(context, AttackerId);
            if (
                attacker != null
                && UndoState.TryGetValue(UndoStateKeys.PrevLastTarget, out var prevLast)
            )
            {
                attacker.LastAttackedTarget = prevLast as CharacterInstance;
            }

            // Restore previous last-attacker mapping for the target and the target's own LastAttacker
            if (target != null)
            {
                if (
                    UndoState.TryGetValue(
                        UndoStateKeys.PrevLastAttackerOfTarget,
                        out var prevLastAttacker
                    )
                )
                {
                    var bb = context.Brain.GetComponent<BattleBrain>();
                    bb?.SetLastAttacker(context, target, prevLastAttacker as CharacterInstance);
                }
                else if (
                    UndoState.TryGetValue(
                        UndoStateKeys.PrevTargetLastAttacker,
                        out var prevTargetLast
                    )
                )
                {
                    var bb = context.Brain.GetComponent<BattleBrain>();
                    bb?.SetLastAttacker(context, target, prevTargetLast as CharacterInstance);
                }
            }

            return true;
        }
    }
}
