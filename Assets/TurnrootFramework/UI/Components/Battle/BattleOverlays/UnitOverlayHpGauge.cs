using TMPro;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Characters.Components;
using Turnroot.Gameplay.Maps;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.GameSettings;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;

namespace Turnroot.UI.Components.Battle.BattleOverlays
{
    public class UnitOverlayHpGauge : UnitOverlayPlane
    {
        public float duration = .25f;
        public CharacterWhich rootCharacterWhich; // NOTE: This uses the current roster type, not the character data which

        private new protected void Awake()
        {
            base.Awake();
            switch (rootCharacterWhich)
            {
                case CharacterWhich.ALLY:
                case CharacterWhich.AVATAR:
                    material.SetColor("_HpColor", GamewideUiSettings.Instance.AllyHpColor);
                    break;
                case CharacterWhich.ENEMY:
                    material.SetColor("_HpColor", GamewideUiSettings.Instance.EnemyHpColor);
                    break;
                case CharacterWhich.NPC:
                    material.SetColor("_HpColor", GamewideUiSettings.Instance.NpcHpColor);
                    break;
            }
        }
        public void UpdateHpGauge(int amount, int maxAmount)
        {
            if (amount < 0 || maxAmount <= 0)
            {
                return;
            }

            float fillAmount = Mathf.Clamp01((float)amount / maxAmount);
            float currentFillAmount = material.GetFloat("_HpAmount");

            switch (GameplayPlayerSettings.Instance.SpeedSetting)
            {
                case GameplayPlayerSettings.GameSpeed.Fast:
                    duration *= .75f;
                    break;
                case GameplayPlayerSettings.GameSpeed.Normal:
                    duration *= 1f;
                    break;
                case GameplayPlayerSettings.GameSpeed.VeryFast:
                    duration *= .5f;
                    break;
            }
            StartCoroutine(LerpFillAmount(currentFillAmount, fillAmount, duration));
        }

        private System.Collections.IEnumerator LerpFillAmount(
            float start,
            float end,
            float duration
        )
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float currentFillAmount = Mathf.Lerp(start, end, t);
                material.SetFloat("_HpAmount", currentFillAmount);
                yield return null;
            }
            material.SetFloat("_HpAmount", end);
        }
    }
}
