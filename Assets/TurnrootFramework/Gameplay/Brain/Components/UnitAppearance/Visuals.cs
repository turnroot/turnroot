using System.Linq;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.GameSettings;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Applies unit visuals to a built model: class outfit materials and colors, unique blendshapes,
    /// and idle/walk clips. Also refreshes the outfit when the unit's class changes.
    /// </summary>
    public partial class UnitAppearanceBrain
    {
        private const string HairShaderName = "Turnroot/Hair Cel Shader";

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
            if (!model.TryGetComponent<UnitModelParts>(out var parts))
            {
                return;
            }

            ApplyOutfitMaterials(unit, parts);
            ApplyAvatarMaterials(unit, parts);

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
            if (!model.TryGetComponent<UnitModelParts>(out var parts))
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
                    var source = sharedMaterials[i];
                    if (source == null)
                    {
                        LogError($"ApplyOutfitMaterials: null material found for {unit.CharacterTemplate.DisplayName}");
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

        /// <summary>
        /// Sets the skin and hair colors on the head/hands mesh, on the non-battle outfit, and on the hair
        /// mesh. The head/hands and non-battle outfit use the general avatar mask, where R is skin and G is hair.
        /// </summary>
        private void ApplyAvatarMaterials(CharacterInstance unit, UnitModelParts parts)
        {
            ApplyAvatarSkinAndHair(parts.GetHeadRenderer(), unit, parts);

            if (!parts.UseBattleOutfit)
            {
                foreach (var renderer in parts.OutfitRenderers)
                {
                    ApplyAvatarSkinAndHair(renderer, unit, parts);
                }
            }

            ApplyHairMaterials(unit, parts);
        }

        private void ApplyAvatarSkinAndHair(Renderer renderer, CharacterInstance unit, UnitModelParts parts)
        {
            if (renderer == null)
            {
                return;
            }

            var sourceMaterials = renderer.sharedMaterials;
            var materials = new Material[sourceMaterials.Length];

            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                var source = sourceMaterials[i];
                materials[i] = source;

                if (source == null)
                {
                    continue;
                }

                var material = parts.GetOrCreateOutfitClone(
                    source,
                    $"{unit.CharacterTemplate.DisplayName}_{source.name}"
                );
                ApplyColorSettings(material, unit);
                material.SetColor("_HairColor", unit.CharacterTemplate.HairColor);
                materials[i] = material;
            }

            renderer.sharedMaterials = materials;
        }

        /// <summary>
        /// Applies the hair color set that matches the unit's hair color to every TurnrootHair material.
        /// Generic units have no hair mesh, so nothing is changed for them.
        /// </summary>
        private void ApplyHairMaterials(CharacterInstance unit, UnitModelParts parts)
        {
            if (parts.Hair == null)
            {
                return;
            }

            if (
                !GameplayGeneralSettings.Instance.TryGetHairColors(
                    unit.CharacterTemplate.HairColor,
                    out var hairColors
                )
            )
            {
                LogWarning($"ApplyHairMaterials: no hair color set matches the hair color of {unit.CharacterTemplate.DisplayName}");
                return;
            }

            foreach (var renderer in parts.Hair.GetComponentsInChildren<Renderer>(true))
            {
                var sourceMaterials = renderer.sharedMaterials;
                var materials = new Material[sourceMaterials.Length];

                for (int i = 0; i < sourceMaterials.Length; i++)
                {
                    var source = sourceMaterials[i];
                    materials[i] = source;

                    if (source == null || source.shader == null || source.shader.name != HairShaderName)
                    {
                        continue;
                    }

                    var material = parts.GetOrCreateOutfitClone(
                        source,
                        $"{unit.CharacterTemplate.DisplayName}_{source.name}"
                    );
                    material.SetColor("_DarkColor", hairColors.DarkColor);
                    material.SetColor("_MediumColor", hairColors.MediumColor);
                    material.SetColor("_HighlightColor", hairColors.HighlightColor);
                    material.SetColor("_GlowColor", hairColors.HighlightGlowColor);
                    material.SetColor("_OutlineColor", hairColors.OutlineColor);
                    materials[i] = material;
                }

                renderer.sharedMaterials = materials;
            }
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
                material.SetTexture("_BaseMap", identity.Base);
            }

            if (identity.TintMask != null)
            {
                material.SetTexture("_TintMask", identity.TintMask);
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
            if (!model.TryGetComponent<UnitAnimationDriver>(out var driver))
            {
                return;
            }

            var inBattle = model.GetComponent<UnitModelParts>()?.UseBattleOutfit ?? true;
            driver.ApplySet(UnitAnimationResolver.Resolve(unit, inBattle));
        }
    }
}
