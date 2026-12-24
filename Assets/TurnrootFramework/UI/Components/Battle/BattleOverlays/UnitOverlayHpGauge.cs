using Turnroot.Characters.Components;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.UI.Components.Battle.BattleOverlays
{
    public class UnitOverlayHpGauge : UnitOverlayPlane
    {
        public float hpChangeDuration = .25f;

        [HideInInspector]
        public CharacterWhich rootCharacterWhich; // NOTE: This uses the current roster type, not the character data which
        private Coroutine _lerpRoutine;

        private protected new void Awake()
        {
            base.Awake();
            var plane = GetComponentInChildren<Renderer>();
            if (plane == null)
            {
                Debug.LogError("UnitOverlayHpGauge needs a Renderer on its plane.");
                return;
            }
            material = plane.material;
        }

        public void Attach(
            Transform targetRoot,
            Vector3 offset,
            CharacterWhich characterWhich,
            float worldScale
        )
        {
            rootCharacterWhich = characterWhich;
            this.targetRoot = targetRoot;
            this.offset = offset;
            ApplyHpColor();
            // Stays parented so it is destroyed with the model, but its world transform is set in LateUpdate
            transform.SetParent(targetRoot, false);
            // Local scale is divided by the parent's scale so the final world scale equals worldScale
            float parentScale =
                targetRoot != null ? Mathf.Max(targetRoot.lossyScale.x, 0.0001f) : 1f;
            transform.localScale = Vector3.one * (worldScale / parentScale);
            FollowTargetRoot(rotateY180: false);
            Appear();
        }

        private void LateUpdate() => FollowTargetRoot();

        private OperationResult ApplyHpColor()
        {
            try
            {
                switch (rootCharacterWhich)
                {
                    case CharacterWhich.ALLY:
                    case CharacterWhich.AVATAR:
                        material.SetColor("_HpColor", GamewideUiSettings.Instance.AllyHpColor);
                        material.SetColor(
                            "_BorderColor",
                            GamewideUiSettings.Instance.AllyHpBorderColor
                        );
                        break;
                    case CharacterWhich.ENEMY:
                        material.SetColor("_HpColor", GamewideUiSettings.Instance.EnemyHpColor);
                        material.SetColor(
                            "_BorderColor",
                            GamewideUiSettings.Instance.EnemyHpBorderColor
                        );
                        break;
                    case CharacterWhich.NPC:
                        material.SetColor("_HpColor", GamewideUiSettings.Instance.NpcHpColor);
                        material.SetColor(
                            "_BorderColor",
                            GamewideUiSettings.Instance.NpcHpBorderColor
                        );
                        break;
                }
            }
            catch (System.Exception e)
            {
                return OperationResult.Failure(
                    $"Failed to apply HP color for {rootCharacterWhich}: {e.Message}",
                    caller: "UnitOverlayHpGauge.ApplyHpColor"
                );
            }
            return OperationResult.Successful();
        }

        public void UpdateHpGauge(int amount, int maxAmount)
        {
            if (amount < 0 || maxAmount <= 0)
            {
                return;
            }
            material.SetFloat("_Flash", 1f);
            float fillAmount = Mathf.Clamp01((float)amount / maxAmount);
            float currentFillAmount = material.GetFloat("_HpAmount");

            float lerpDuration = hpChangeDuration;
            switch (GameplayPlayerSettings.Instance.SpeedSetting)
            {
                case GameplayPlayerSettings.GameSpeed.Fast:
                    lerpDuration *= .75f;
                    break;
                case GameplayPlayerSettings.GameSpeed.VeryFast:
                    lerpDuration *= .5f;
                    break;
            }

            // Restart the lerp so rapid hits don't run overlapping coroutines.
            if (_lerpRoutine != null)
            {
                StopCoroutine(_lerpRoutine);
            }
            _lerpRoutine = StartCoroutine(
                LerpFillAmount(currentFillAmount, fillAmount, lerpDuration)
            );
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
                float flashAmount = 1f - currentFillAmount;
                material.SetFloat("_Flash", flashAmount);
                material.SetFloat("_HpAmount", currentFillAmount);
                yield return null;
            }
            material.SetFloat("_Flash", 0f);
            material.SetFloat("_HpAmount", end);
        }
    }
}
