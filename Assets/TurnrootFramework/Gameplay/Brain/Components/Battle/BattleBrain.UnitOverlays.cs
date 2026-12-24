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
        private void HandleModelSpawnedForUnitOverlays(ModelSpawnedEvent evt)
        {
            if (BattleObject?.Context == null || evt.Unit == null || evt.Model == null)
            {
                return;
            }

            var hpPrefab = GamewideUiSettings.Instance.HpGaugeOverlayPrefab;
            var weaponTypePrefab = GamewideUiSettings.Instance.EquippedWeaponTypeOverlayPrefab;
            if (hpPrefab == null || weaponTypePrefab == null)
            {
                "BattleBrain: HpGaugeOverlayPrefab or EquippedWeaponTypeOverlayPrefab is not set in GamewideUiSettings".LogWarning();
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
            var gaugeObject = Instantiate(hpPrefab);
            var weaponTypeObject = Instantiate(weaponTypePrefab);
            if (!gaugeObject.TryGetComponent<UnitOverlayHpGauge>(out var gauge))
            {
                "BattleBrain: HpGaugeOverlayPrefab has no UnitOverlayHpGauge component".LogWarning();
                Destroy(gaugeObject);
                return;
            }
            if (
                !weaponTypeObject.TryGetComponent<UnitOverlayEquippedWeaponType>(out var weaponType)
            )
            {
                "BattleBrain: EquippedWeaponTypeOverlayPrefab has no UnitOverlayEquippedWeaponType component".LogWarning();
                Destroy(weaponTypeObject);
                return;
            }
            gauge.Attach(
                evt.Model.transform,
                uiSettings.HpGaugeOverlayOffset,
                evt.Unit.CharacterTemplate.Which,
                uiSettings.ModelsScale * uiSettings.HpGaugeOverlayScale
            );
            weaponType.Attach(
                evt.Unit,
                evt.Model.transform,
                uiSettings.EquippedWeaponTypeOverlayOffset,
                uiSettings.ModelsScale * uiSettings.EquippedWeaponTypeOverlayScale
            );
            overlays[evt.UnitId] = new UnitOverlayPlane[] { gauge, weaponType };
            RefreshHpGauge(evt.Unit);
        }

        private void HandleUnitDamagedForHpGauge(UnitDamagedEvent evt) =>
            RefreshHpGauge(evt.Target);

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
