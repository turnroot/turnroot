using Turnroot.Characters;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Handles mount spawning, attachment, and management for mounted unit classes.
    /// </summary>
    public partial class UnitAppearanceBrain
    {
        public OperationResult AttachMountToUnit(CharacterInstance unit, GameObject unitModel)
        {
            var validation = OperationResultGuards.All(
                OperationResultGuards.RequireNotNull(unit, nameof(unit)),
                OperationResultGuards.RequireNotNull(unitModel, nameof(unitModel))
            );
            if (!validation.Success)
            {
                return validation;
            }

            var classData = unit.CurrentClassTemplate;
            if (classData == null || classData.Identity == null)
            {
                return OperationResult.Successful();
            }

            if (!classData.Identity.IsMountedClass())
            {
                return OperationResult.Successful();
            }

            if (!classData.Identity.HasMountVisuals())
            {
                var msg =
                    "Class "
                    + classData.GetClassName()
                    + " is mounted but has no mount prefab configured";
                LogWarning(msg);
                return OperationResult.Successful();
            }

            ClearMountFromUnit(unit);

            var mountPrefab = classData.Identity.MountPrefab;
            var mountInstance = Instantiate(mountPrefab, unitModel.transform.parent);
            if (mountInstance == null)
            {
                return OperationResult.Failure(
                    $"Failed to instantiate mount prefab for {unit.CharacterTemplate?.DisplayName}"
                );
            }

            mountInstance.name = $"{unit.CharacterTemplate?.DisplayName}_Mount_{unit.Id}";
            mountInstance.transform.SetPositionAndRotation(
                unitModel.transform.position,
                unitModel.transform.rotation
            );
            // The mount takes the rider's base scale. The rider keeps only its height ratio on top,
            // so the scale is not applied twice.
            var riderParts = unitModel.GetComponent<UnitModelParts>();
            var baseScale = riderParts != null ? riderParts.BaseScale : unitModel.transform.localScale;
            var heightScale = riderParts != null ? riderParts.HeightScale : 1f;
            mountInstance.transform.localScale = baseScale;

            // Set up animator - use MountAnimator if provided
            var animator =
                mountInstance.GetComponent<Animator>() ?? mountInstance.AddComponent<Animator>();
            // The spline owns the mount's position, so its clips must not move it.
            animator.applyRootMotion = false;

            // Assign mount-specific animator controller if configured.
            if (classData.Identity.MountAnimator != null)
            {
                animator.runtimeAnimatorController = classData.Identity.MountAnimator;
            }
            else
            {
                var displayName = unit.CharacterTemplate?.DisplayName ?? "<unknown>";
                LogWarning(
                    $"No animator controller available for mount of {displayName}. Set MountAnimator on the class identity."
                );
            }

            // Make unit a child of the mount with offset
            unitModel.transform.SetParent(mountInstance.transform, false);
            unitModel.transform.localScale = Vector3.one * heightScale;
            unitModel.transform.SetLocalPositionAndRotation(
                classData.Identity.MountOffset,
                Quaternion.identity
            );

            _mountModels[unit.Id] = mountInstance;
            unit.CurrentMountModel = mountInstance;
            unit.IsMounted = true;
            HandleMountStateChanged(unit);
            ApplyAnimationClips(unit, unitModel);

            return OperationResult.Successful();
        }

        public void HandleBattleUnitMounts(CharacterInstance unit)
        {
            try
            {
                var unitModel = GetModelForUnit(unit.Id);

                if (unit.IsMounted)
                {
                    return;
                }

                AttachMountToUnit(unit, unitModel);
            }
            catch (System.Exception ex)
            {
                LogError(
                    $"HandleBattleUnitMounts: Exception occurred while mounting {unit?.Id}: {ex}"
                );
            }
        }

        public void HandleBattleUnitDismounts(CharacterInstance unit)
        {
            try
            {
                var unitModel = GetModelForUnit(unit.Id);

                if (!unit.IsMounted)
                {
                    return;
                }

                DismountUnit(unit, unitModel);
            }
            catch (System.Exception ex)
            {
                LogError(
                    $"HandleBattleUnitDismounts: Exception occurred while dismounting {unit?.Id}: {ex}"
                );
            }
        }

        public OperationResult DismountUnit(CharacterInstance unit, GameObject unitModel)
        {
            var validation = OperationResultGuards.All(
                OperationResultGuards.RequireNotNull(unit, nameof(unit)),
                OperationResultGuards.RequireNotNull(unitModel, nameof(unitModel))
            );
            if (!validation.Success)
            {
                return validation;
            }

            if (!unit.IsMounted || unit.CurrentMountModel == null)
            {
                return OperationResult.Successful();
            }

            var mountModel = unit.CurrentMountModel;

            // Look up the actual unit model from BattlePreparationObject to ensure we have the correct reference
            var prep = _brain.battleBrain.PreparationObject;
            var actualUnitModel = prep?.GetModelForUnit(unit.Id);
            if (actualUnitModel == null)
            {
                return OperationResult.Failure(
                    $"Cannot dismount {unit.CharacterTemplate?.DisplayName}: unit model not found in registry"
                );
            }

            // Store mount's world position before dismounting
            var worldPosition = mountModel.transform.position;
            var worldRotation = mountModel.transform.rotation;
            var originalParent = mountModel.transform.parent;

            // Re-parent unit back to original parent
            // Keep the world scale when re-parenting, so the rider returns to its unmounted size.
            actualUnitModel.transform.SetParent(originalParent, true);
            actualUnitModel.transform.position = worldPosition;
            actualUnitModel.transform.rotation = worldRotation;

            ClearMountFromUnit(unit);
            ApplyAnimationClips(unit, actualUnitModel);

            return OperationResult.Successful();
        }

        public void ClearMountFromUnit(CharacterInstance unit)
        {
            if (unit == null)
            {
                return;
            }

            // Get the mount instance from dictionary (single source of truth)
            GameObject mountToDestroy = null;
            if (_mountModels.ContainsKey(unit.Id))
            {
                mountToDestroy = _mountModels[unit.Id];
            }
            else if (unit.CurrentMountModel != null)
            {
                // Fallback if dictionary is out of sync
                mountToDestroy = unit.CurrentMountModel;
            }

            // If there's a mount to destroy, detach the unit model first
            if (mountToDestroy != null)
            {
                // Re-parent the unit model back to the mount's parent before destroying the mount
                var prep = _brain.battleBrain.PreparationObject;
                var unitModel = prep?.GetModelForUnit(unit.Id);
                if (unitModel != null)
                {
                    // Preserve world transform
                    var mountParent = mountToDestroy.transform.parent;
                    unitModel.transform.SetParent(mountParent, true);
                }

                // Now safely destroy the mount
                mountToDestroy.SetActive(false);
                Destroy(mountToDestroy);
            }

            // Clean up references (only destroy once via mountToDestroy above)
            if (_mountModels.ContainsKey(unit.Id))
            {
                _mountModels.Remove(unit.Id);
            }

            unit.CurrentMountModel = null;
            unit.IsMounted = false;
            HandleMountStateChanged(unit);
        }

        private void HandleMountStateChanged(CharacterInstance unit)
        {
            var battleBrain = _brain?.battleBrain;
            var context = battleBrain?.BattleObject?.Context;
            if (context == null || unit == null)
            {
                return;
            }

            context.InvalidateUnitTileCache(unit);
            context.InvalidatePathfindingParameters(unit.Id);
            battleBrain.ClearAICache();
            if (context.Unit?.UnitInstance == unit)
            {
                context.UpdateTargetsInRange();
            }
        }

        public bool ShouldUnitBeMounted(CharacterInstance unit)
        {
            if (unit == null)
            {
                return false;
            }

            var classData = unit.CurrentClassTemplate;
            return classData != null
                && classData.Identity != null
                && classData.Identity.IsMountedClass()
                && classData.Identity.HasMountVisuals();
        }
    }
}
