using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters;
using Turnroot.Characters.CharacterClass;
using Turnroot.Utilities;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Handles unit visual configuration including materials, colors, textures, and blendshapes.
    /// </summary>
    public partial class UnitAppearanceBrain
    {
        /// <summary>
        /// Applies visual configuration to a model.
        /// Only called once during initial model creation.
        /// </summary>
        private void ApplyVisuals(CharacterInstance unit, GameObject model)
        {
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();

            if (renderer != null)
            {
                unit.SetRenderer(renderer);

                ApplyMaterials(unit);

                if (unit.CharacterTemplate.IsUnique) // generic units don't have blendshapes
                {
                    SetBlendshapes(unit);
                }
            }

            SetupWalkAnimation(model, unit);
        }

        private void ApplyMaterials(CharacterInstance unit) => GetUnitOutfitMaterial(unit);

        public Material GetUnitOutfitMaterial(CharacterInstance unit)
        {
            // Do not create or apply class outfit material for non-battle models

            if (!unit.UseBattleModel)
            {
                return null;
            }

            var classInst = unit.GetCurrentClass();

            // Respect class HasOutfit flag
            if (classInst?.ClassData == null || !classInst.ClassData.HasOutfit)
            {
                return null;
            }

            // Ensure the runtime class instance is initialized with the class renderer
            // so GetOrCreateMaterial can clone the class prefab's material (correct shader).
            InitializeClassVisuals(classInst, unit);

            var material = GetOrCreateMaterial(unit, classInst);

            // Apply the class outfit material to all outfit renderers (includes hat renderers)
            var outfitRenderers = GetOutfitRenderers(unit, classInst).ToArray();
            if (outfitRenderers == null || outfitRenderers.Length == 0)
            {
                LogWarning(
                    "GetUnitOutfitMaterial: no outfit renderers found; skipping material application"
                );
                return null;
            }

            ApplyMaterialToRenderers(outfitRenderers, material);

            // class visuals were initialized above
            ApplyColorSettings(material, unit);

            ApplyClassTextures(material, classInst);

            return material;
        }

        private void InitializeClassVisuals(
            CharacterClassDataInstance classInst,
            CharacterInstance unit
        )
        {
            if (classInst == null)
            {
                return;
            }

            var renderer = classInst.MeshRenderer ?? unit.Renderer;

            if (renderer != null)
            {
                classInst.InitializeWithRenderer(renderer);
            }
        }

        private Material GetOrCreateMaterial(
            CharacterInstance unit,
            CharacterClassDataInstance classInst
        )
        {
            var className = classInst?.ClassData?.GetClassName() ?? string.Empty;

            if (unit.classNameToOutfitMaterials.TryGetValue(className, out var existing))
            {
                return existing;
            }

            // Prefer cloning the class prefab's non-hair material so the variant uses the same shader as the prefab.
            Material baseMat = null;
            var renderer = classInst?.MeshRenderer;
            if (renderer != null)
            {
                var shared = renderer.sharedMaterials ?? new Material[0];
                if (shared.Length > 0)
                {
                    foreach (var m in shared)
                    {
                        if (m != null)
                        {
                            baseMat = m;
                            break;
                        }
                    }
                }
            }

            var material =
                baseMat != null
                    ? new Material(baseMat)
                    {
                        name = $"{unit.CharacterTemplate.DisplayName}_{className}_Outfit",
                    }
                    : new Material(_settings.UnitOutfitMaterialTemplate)
                    {
                        name = $"{unit.CharacterTemplate.DisplayName}_{className}_OutfitMaterial",
                    };
            unit.classNameToOutfitMaterials[className] = material;

            return material;
        }

        private void ApplyMaterialToRenderers(SkinnedMeshRenderer[] renderers, Material material)
        {
            foreach (var r in renderers)
            {
                if (r == null)
                {
                    continue;
                }

                // Single-slot renderer — replace the first material
                var shared = r.sharedMaterials ?? new Material[0];
                if (shared.Length <= 1)
                {
                    r.material = material;
                    continue;
                }

                // Multi-material renderer: replace all slots with the outfit material (class prefabs must not include hair).
                var newMats = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    newMats[i] = material;
                }

                r.materials = newMats;
            }
        }

        public static void ApplyColorSettings(Material material, CharacterInstance unit) =>
            ApplyColorSettings(material, unit.CharacterTemplate);

        private void TintHairMaterials(CharacterInstance unit, GameObject root)
        {
            var hair = root.transform.Find("Hair");
            if (hair == null)
            {
                return;
            }

            foreach (var renderer in hair.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null)
                {
                    continue;
                }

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
        /// Returns the renderers that should receive blendshape updates.
        /// Includes only outfit renderers, excludes head/hands and hair.
        /// </summary>
        private IEnumerable<SkinnedMeshRenderer> GetBlendshapeRenderers(
            CharacterInstance unit,
            CharacterClassDataInstance classInst
        ) => GetOutfitRenderers(unit, classInst);

        /// <summary>
        /// Returns the renderers that should receive outfit materials.
        /// Excludes head/hands and hair so they remain un-tinted.
        /// </summary>
        private IEnumerable<SkinnedMeshRenderer> GetOutfitRenderers(
            CharacterInstance unit,
            CharacterClassDataInstance classInst
        )
        {
            var list = new List<SkinnedMeshRenderer>();

            if (unit?.Renderer != null)
            {
                var primary = unit.Renderer;

                var root = primary.gameObject.transform.parent;

                var searchRoot = root != null ? root.gameObject : primary.gameObject;

                foreach (var r in searchRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var rn = r.gameObject.name ?? string.Empty;

                    if (
                        !rn.StartsWith("HeadHands")
                        && !rn.Equals("Hair")
                        && !rn.StartsWith("NonBattleOutfit")
                    )
                    {
                        list.Add(r);
                    }
                }
            }

            if (classInst?.MeshRenderer != null && !list.Contains(classInst.MeshRenderer))
            {
                list.Add(classInst.MeshRenderer);
            }

            return list.Distinct();
        }

        private Dictionary<CharacterInstance, bool> _blendshapesApplied = new();

        public OperationResult SetBlendshapes(CharacterInstance unit)
        {
            if (_blendshapesApplied.TryGetValue(unit, out var applied) && applied)
            {
                return OperationResult.Successful();
            }

            _blendshapesApplied[unit] = true;

            var weights = unit.CharacterTemplate.Blendshapes;

            var names = weights.BlendshapeNames ?? new string[0];

            var renderers = GetBlendshapeRenderers(unit, unit.GetCurrentClass()).ToArray();

            if (renderers.Length == 0)
            {
                LogWarning(
                    $"SetBlendshapes: no outfit renderers found for {unit.CharacterTemplate.DisplayName}"
                );
                return OperationResult.Successful(); // Non-breaking warning
            }

            var failedCount = 0;

            foreach (var shapeName in names)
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
                    $"SetBlendshapes: failed to apply {failedCount} blendshapes for {unit.CharacterTemplate.DisplayName}"
                );
            }

            return OperationResult.Successful();
        }

        private bool ApplyBlendshapeToRenderers(
            SkinnedMeshRenderer[] renderers,
            string name,
            float weight
        )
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
    }
}
