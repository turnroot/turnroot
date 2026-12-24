using Turnroot.Characters;
using Turnroot.Characters.Components;
using Turnroot.Gameplay.Brain;
using Turnroot.Gameplay.Objects;
using Turnroot.Gameplay.PlayerSettings;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.UI.Components.Battle.BattleOverlays
{
    public class UnitOverlayEquippedWeaponType : UnitOverlayPlane
    {
        private Brain brain;
        private bool subscribed;
        private CharacterInstance characterInstance;

        private protected new void Awake()
        {
            base.Awake();
            var plane = GetComponentInChildren<Renderer>();
            if (plane == null)
            {
                Debug.LogError("UnitOverlayEquippedWeaponType needs a Renderer on its plane.");
                return;
            }
            material = plane.material;
        }

        public void Attach(
            CharacterInstance character,
            Transform targetRoot,
            Vector3 offset,
            float worldScale
        )
        {
            characterInstance = character;
            this.targetRoot = targetRoot;
            this.offset = offset;
            transform.SetParent(targetRoot, false);
            float parentScale =
                targetRoot != null ? Mathf.Max(targetRoot.lossyScale.x, 0.0001f) : 1f;
            transform.localScale = Vector3.one * (worldScale / parentScale);
            FollowTargetRoot();
            Appear();
        }

        private void LateUpdate()
        {
            FollowTargetRoot();
            if (brain == null)
            {
                brain = Brain.Instance;
            }
            if (!subscribed)
            {
                brain.OnItemEquipped += HandleItemEquipped;
                brain.OnPreBattleCompleted += HandlePreBattleCompleted;
                brain.OnItemUnequipped += HandleItemUnequipped;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && brain != null)
            {
                brain.OnItemEquipped -= HandleItemEquipped;
                brain.OnPreBattleCompleted -= HandlePreBattleCompleted;
                brain.OnItemUnequipped -= HandleItemUnequipped;
                subscribed = false;
            }
        }

        private void HandleItemEquipped(CharacterInstance character, ObjectItemInstance item)
        {
            if (character != characterInstance)
            {
                return;
            }
            ApplyWeaponType(item);
        }

        private void HandleItemUnequipped(CharacterInstance character, ObjectItemInstance item)
        {
            if (character != characterInstance)
            {
                return;
            }
            ApplyWeaponType(item);
        }

        private void HandlePreBattleCompleted() =>
            HandleEquippedWeaponType(characterInstance, characterInstance.GetEquippedWeapon());

        private OperationResult HandleEquippedWeaponType(
            CharacterInstance character,
            ObjectItemInstance item
        )
        {
            try
            {
                ApplyWeaponType(item);
            }
            catch (System.Exception e)
            {
                return OperationResult.Failure(
                    $"Failed to apply weapon type icon for character {characterInstance?.Id}. Exception: {e.Message}",
                    caller: "UnitOverlayEquippedWeaponType.HandlePreBattleCompleted"
                );
            }
            return OperationResult.Successful();
        }

        private OperationResult ApplyWeaponType(ObjectItemInstance item)
        {
            try
            {
                var type = item?.Template?.WeaponType;
                var icon = type.Icon;
                material.SetTexture("_Texture", icon.texture);
            }
            catch (System.Exception e)
            {
                return OperationResult.Failure(
                    $"Failed to apply weapon type icon for item {item?.Template?.Id}. Exception: {e.Message}",
                    caller: "UnitOverlayEquippedWeaponType.ApplyWeaponType"
                );
            }
            return OperationResult.Successful();
        }
    }
}
