using System.Collections.Generic;
using Turnroot.Characters;
using Turnroot.Characters.Stats;
using Turnroot.Gameplay.Brain.Events;
using Turnroot.GameSettings;
using Turnroot.UI.Components.Battle.BattleOverlays;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    public partial class BattleBrain
    {
        private void HandleModelSpawnedForHpGauge(ModelSpawnedEvent evt)
        {
            if (BattleObject?.Context == null || evt.Unit == null || evt.Model == null)
            {
                return;
            }

            var prefab = GamewideUiSettings.Instance.HpGaugeOverlayPrefab;
            if (prefab == null)
            {
                "BattleBrain: HpGaugeOverlayPrefab is not set in GamewideUiSettings".LogWarning();
                return;
            }

            var overlays = BattleObject.Context.UnitOverlayPlanes;
            if (overlays.TryGetValue(evt.UnitId, out var existing))
            {
                foreach (var plane in existing)
                {
                    if (plane != null)
                    {
                        Destroy(plane.gameObject);
                    }
                }
            }

            var uiSettings = GamewideUiSettings.Instance;
            var gaugeObject = Instantiate(prefab);
            var gauge = gaugeObject.GetComponent<UnitOverlayHpGauge>();
            if (gauge == null)
            {
                "BattleBrain: HpGaugeOverlayPrefab has no UnitOverlayHpGauge component".LogWarning();
                Destroy(gaugeObject);
                return;
            }
            // Tall units have their heads higher, so the gauge offset grows with the model's height.
            var heightScale = evt.Model.GetComponent<UnitModelParts>()?.HeightScale ?? 1f;
            gauge.Attach(
                evt.Model.transform,
                uiSettings.HpGaugeOverlayOffset * heightScale,
                evt.Unit.CharacterTemplate.Which,
                uiSettings.ModelsScale * uiSettings.HpGaugeOverlayScale
            );
            overlays[evt.UnitId] = new UnitOverlayPlane[] { gauge };
            RefreshHpGauge(evt.Unit);
        }

        private void HandleUnitDamagedForHpGauge(UnitDamagedEvent evt) => RefreshHpGauge(evt.Target);

        private void HandleUnitHealedForHpGauge(UnitHealedEvent evt) => RefreshHpGauge(evt.Target);

        // TODO: Units that leave the battlefield without being defeated are not supported yet.
        // When that exists, their gauges should also be hidden here or on despawn.
        private void HandleUnitDefeatedForHpGauge(UnitDefeatedEvent evt)
        {
            foreach (var gauge in GetHpGauges(evt.Unit))
            {
                gauge.Disappear();
            }
        }

        private void HandleItemUsedForHpGauge(ItemUsedEvent evt)
        {
            RefreshHpGauge(evt.User);
            RefreshHpGauge(evt.Target);
        }

        private void HandleUnitTurnStartedForHpGauge(CharacterInstance unit) =>
            RefreshHpGauge(unit);

        private void HandleCombatEndedForHpGauge(
            CharacterInstance attacker,
            CharacterInstance defender
        )
        {
            RefreshHpGauge(attacker);
            RefreshHpGauge(defender);
        }

        /// <summary>Syncs a unit's gauges to its current HP. Hidden at 0 HP and shown otherwise.</summary>
        public void RefreshHpGauge(CharacterInstance unit)
        {
            var health = unit?.GetBoundedStat(BoundedStatType.Health);
            if (health == null)
            {
                return;
            }

            int currentHp = Mathf.Max(0, Mathf.RoundToInt(health.Current));
            int maxHp = Mathf.RoundToInt(health.Max);
            bool isAlive = currentHp > 0 && !unit.IsDefeatedInCurrentBattle;
            foreach (var gauge in GetHpGauges(unit))
            {
                gauge.UpdateHpGauge(currentHp, maxHp);
                if (isAlive)
                {
                    gauge.Appear();
                }
                else
                {
                    gauge.Disappear();
                }
            }
        }

        private IEnumerable<UnitOverlayHpGauge> GetHpGauges(CharacterInstance unit)
        {
            if (unit == null || BattleObject?.Context == null)
            {
                yield break;
            }
            if (!BattleObject.Context.UnitOverlayPlanes.TryGetValue(unit.Id, out var planes))
            {
                yield break;
            }
            foreach (var plane in planes)
            {
                if (plane is UnitOverlayHpGauge gauge)
                {
                    yield return gauge;
                }
            }
        }
    }
}
