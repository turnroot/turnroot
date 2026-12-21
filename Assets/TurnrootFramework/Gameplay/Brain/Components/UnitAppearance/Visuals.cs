using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Applies unit visuals to a built model: class outfit materials and colors, unique blendshapes,
    /// and idle/walk clips. Also refreshes the outfit when the unit's class changes.
    /// </summary>
    public partial class UnitAppearanceBrain
    {
        private void HandleCharacterClassChanged(CharacterInstance character)
        {
            var model = character == null ? null : GetModelForUnit(character.Id);
            if (model != null)
            {
                RefreshClassVisuals(character, model);
            }
        }

        private void ApplyVisuals(CharacterInstance unit, GameObject model)
        {
            var parts = model.GetComponent<UnitModelParts>();
            if (parts == null)
            {
                return;
            }

            ApplyOutfitMaterials(unit, parts);

            // Generic units don't have blendshapes.
            if (unit.CharacterTemplate.IsUnique)
            {
                ApplyBlendshapes(unit, parts);
            }

            ApplyAnimationClips(unit, model);
        }

        /// <summary>
        /// Rebuilds the battle outfit after a class change and reapplies visuals. Non-battle outfits
        /// don't depend on class, so for those only the clips are refreshed.
        /// </summary>
        private void RefreshClassVisuals(CharacterInstance unit, GameObject model)
        {
            var parts = model.GetComponent<UnitModelParts>();
            if (parts == null)
            {
                return;
            }

            if (parts.UseBattleOutfit)
            {
                if (parts.Outfit != null)
                {
                    Destroy(parts.Outfit);
                }

                parts.ReleaseOutfitClones();
                parts.Outfit = CreateOutfitMesh(unit, model, battleOutfit: true, out bool isClassOutfit);
                parts.OutfitIsClass = isClassOutfit;
                AdoptIntoRig(parts.Outfit, model, parts.Armature);

                var body = parts.GetBodyRenderer() ?? parts.GetHeadRenderer();
                if (body != null)
                {
                    unit.SetRenderer(body);
                }
            }

            ApplyVisuals(unit, model);
        }

        /// <summary>
        /// Tints the class outfit. Each outfit material is cloned for this model and given the unit's
        /// colors and the class textures, so a hat or other extra slot keeps its own material.
        /// Non-battle and fallback outfits keep their authored materials.
        /// </summary>
        private void ApplyOutfitMaterials(CharacterInstance unit, UnitModelParts parts)
        {
            var classInst = unit.GetCurrentClass();
            if (!parts.UseBattleOutfit || !parts.OutfitIsClass || classInst?.ClassData == null)
            {
                return;
            }

            var body = parts.GetBodyRenderer();
            if (body != null)
            {
                classInst.InitializeWithRenderer(body);
            }

            var cloneName = $"{unit.CharacterTemplate.DisplayName}_{classInst.ClassData.GetClassName()}_Outfit";

            foreach (var renderer in parts.OutfitRenderers)
            {
                var sharedMaterials = renderer.sharedMaterials;
                var tinted = new Material[sharedMaterials.Length];

                for (int i = 0; i < sharedMaterials.Length; i++)
                {
                    var source = sharedMaterials[i] ?? _settings?.UnitOutfitMaterialTemplate;
                    if (source == null)
                    {
                        continue;
                    }

                    var material = parts.GetOrCreateOutfitClone(source, cloneName);
                    ApplyColorSettings(material, unit);
                    ApplyClassTextures(material, classInst);
                    tinted[i] = material;
                }

                renderer.sharedMaterials = tinted;
            }
        }

        public static void ApplyColorSettings(Material material, CharacterInstance unit) =>
            ApplyColorSettings(material, unit.CharacterTemplate);

        private void TintHairMaterials(CharacterInstance unit, GameObject hair)
        {
            if (hair == null)
            {
                return;
            }

            foreach (var renderer in hair.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in renderer.materials)
                {
                    ApplyColorSettings(material, unit);
                }
            }
        }

        public static void ApplyColorSettings(Material material, CharacterData template)
        {
            // Two shaders with different property naming
            material.SetColor("_Accent_Color_1", template.AccentColor1);
            material.SetColor("_AccentColor1", template.AccentColor1);

            material.SetColor("_Accent_Color_2", template.AccentColor2);
            material.SetColor("_AccentColor2", template.AccentColor2);

            material.SetColor("_Accent_Color_3", template.AccentColor3);
            material.SetColor("_AccentColor3", template.AccentColor3);

            material.SetColor("_Skin_Color", template.SkinColor);
            material.SetColor("_SkinColor", template.SkinColor);
        }

        private void ApplyClassTextures(Material material, CharacterClassDataInstance classInst)
        {
            var identity = classInst?.ClassData.Identity;

            if (identity == null)
            {
                return;
            }

            if (identity.Base != null)
            {
                material.SetTexture("_Base", identity.Base);
            }

            if (identity.MSE != null)
            {
                material.SetTexture("_MSE", identity.MSE);
            }

            if (identity.TintMask != null)
            {
                material.SetTexture("_Tint_Mask", identity.TintMask);
            }
        }

        /// <summary>
        /// Applies the unit's unique blendshape weights to the body outfit. Runs on every model build,
        /// so rebuilt or respawned models get the same shape as the first one.
        /// </summary>
        private void ApplyBlendshapes(CharacterInstance unit, UnitModelParts parts)
        {
            var weights = unit.CharacterTemplate.Blendshapes;
            var renderers = parts.OutfitRenderers.ToArray();

            if (renderers.Length == 0)
            {
                LogWarning($"ApplyBlendshapes: no outfit renderers found for {unit.CharacterTemplate.DisplayName}");
                return;
            }

            var failedCount = 0;

            foreach (var shapeName in weights.BlendshapeNames ?? new string[0])
            {
                var weight = weights.GetBlendshapeByName(shapeName);

                if (!ApplyBlendshapeToRenderers(renderers, shapeName, weight))
                {
                    failedCount++;
                }
            }

            if (failedCount > 0)
            {
                LogWarning(
                    $"ApplyBlendshapes: failed to apply {failedCount} blendshapes for {unit.CharacterTemplate.DisplayName}"
                );
            }
        }

        private bool ApplyBlendshapeToRenderers(SkinnedMeshRenderer[] renderers, string name, float weight)
        {
            bool applied = false;

            foreach (var r in renderers)
            {
                if (r?.sharedMesh == null)
                {
                    continue;
                }

                int index = r.sharedMesh.GetBlendShapeIndex(name);

                if (index >= 0)
                {
                    r.SetBlendShapeWeight(index, weight);

                    applied = true;
                }
            }

            return applied;
        }

        private void ApplyAnimationClips(CharacterInstance unit, GameObject model)
        {
            var driver = model.GetComponent<UnitAnimationDriver>();
            if (driver == null)
            {
                return;
            }

            var inBattle = model.GetComponent<UnitModelParts>()?.UseBattleOutfit ?? true;
            driver.ApplySet(UnitAnimationResolver.Resolve(unit, inBattle));
        }
    }
}
