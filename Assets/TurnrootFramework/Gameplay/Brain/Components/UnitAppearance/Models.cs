using System.Collections.Generic;
using System.Linq;
using Turnroot.Characters;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Handles unit model creation: builds the outfit, head/hands and hair parts, binds them to one
    /// shared skeleton, and adds the Humanoid Animator and animation driver.
    /// </summary>
    public partial class UnitAppearanceBrain
    {
        #region Model Creation
        public GameObject GetModelForUnit(string unitId)
        {
            var prep = _brain.battleBrain.PreparationObject;
            return prep?.GetModelForUnit(unitId);
        }

        /// <summary>
        /// Builds a complete unit model under <paramref name="root"/> and applies its visuals.
        /// Battle and hub units both use this path.
        /// </summary>
        /// <param name="battleOutfit">
        /// True for the class battle outfit; false for the unit's non-battle outfit (used in the hub).
        /// </param>
        public GameObject CreateModelForUnit(
            CharacterInstance unit,
            GameObject root = null,
            bool battleOutfit = true
        )
        {
            if (root == null)
            {
                root = new GameObject($"{unit.CharacterTemplate.DisplayName}_Root");
            }

            if (!root.TryGetComponent<AudioSource>(out _))
            {
                root.AddComponent<AudioSource>();
            }

            var parts = root.AddComponent<UnitModelParts>();
            parts.UseBattleOutfit = battleOutfit;
            parts.BaseScale = root.transform.localScale;
            parts.HeightScale = unit.CharacterTemplate.HeightScale;
            root.transform.localScale = parts.BaseScale * parts.HeightScale;
            parts.Outfit = CreateOutfitMesh(unit, root, battleOutfit, out bool isClassOutfit);
            parts.OutfitIsClass = isClassOutfit;
            parts.HeadAndHands = InstantiatePart(
                unit.CharacterTemplate.HeadAndHandsPrefab,
                root,
                "HeadAndHands"
            );

            // Hair is a unique-character feature; generic units never get a hair mesh.
            if (unit.CharacterTemplate.IsUnique)
            {
                parts.Hair = InstantiatePart(unit.CharacterTemplate.HairPrefab, root, "Hair");
            }

            UnifyBoneHierarchies(root, parts);

            if (parts.Outfit != null && parts.GetBodyRenderer() == null)
            {
                LogWarning(
                    $"CreateModelForUnit: '{parts.Outfit.name}' has no mesh tagged Body (UnitOutfitPart). The unit will use its head renderer."
                );
            }

            var body = parts.GetBodyRenderer() ?? parts.GetHeadRenderer();
            unit.SetRenderer(body ?? CreatePlaceholderRenderer(unit, root));

            var animator = root.AddComponent<Animator>();
            animator.avatar = ResolveHumanoidAvatar(root, animator);

            // Root motion stays off: the movement spline and hub adapter own the unit's position.
            animator.applyRootMotion = false;
            unit.AnimationDriver = root.AddComponent<UnitAnimationDriver>();
            unit.AnimationController = unit.AnimationDriver.Initialize(animator);

            AttachHairSimulation(unit, root);
            ApplyVisuals(unit, root);

            return root;
        }

        #endregion

        #region Outfit and Head Assembly

        private void AttachHairSimulation(CharacterInstance unit, GameObject root)
        {
            if (_settings == null || !_settings.ProceduralHairSimulation)
            {
                return;
            }

            var chains = unit.CharacterTemplate.ProceduralBoneChains;
            if (chains == null || chains.Length == 0)
            {
                return;
            }

            var driver = root.AddComponent<HairSimulationDriver>();
            driver.Initialize(unit.CharacterTemplate, _brain);
        }

        /// <summary>
        /// Builds the outfit: the class battle outfit when in battle and the class provides one,
        /// otherwise the unit's non-battle outfit.
        /// </summary>
        private GameObject CreateOutfitMesh(
            CharacterInstance unit,
            GameObject parent,
            bool battleOutfit,
            out bool isClassOutfit
        )
        {
            GameObject classOutfit = null;
            if (battleOutfit && TryGetClassOutfit(unit, parent, out classOutfit))
            {
                isClassOutfit = true;
                return classOutfit;
            }

            isClassOutfit = false;

            var nonBattle = unit.CharacterTemplate.NonBattleOutfitPrefab;
            if (nonBattle != null)
            {
                if (battleOutfit && unit.GetCurrentClass()?.ClassData?.HasOutfit == true)
                {
                    LogWarning(
                        $"CreateOutfitMesh: no class model prefab for {unit.CharacterTemplate.DisplayName}; using its non-battle outfit."
                    );
                }

                return TryInstantiatePrefab(
                    nonBattle,
                    parent.transform,
                    "NonBattleOutfit",
                    "CreateOutfitMesh"
                );
            }

            LogError(
                $"CreateOutfitMesh: no outfit prefab for {unit.CharacterTemplate.DisplayName}. Assign a class model prefab or a NonBattleOutfitPrefab."
            );
            return null;
        }

        private bool TryGetClassOutfit(
            CharacterInstance unit,
            GameObject parent,
            out GameObject outfit
        )
        {
            outfit = null;
            var classInst = unit.GetCurrentClass();
            if (classInst?.ClassData == null || !classInst.ClassData.HasOutfit)
            {
                return false;
            }

            var pronounKey = unit.CharacterTemplate.CharacterPronouns.GetPronounKey();
            var prefab = classInst.ClassData.Identity.GetClassModelPrefab(pronounKey);
            if (prefab == null)
            {
                return false;
            }

            var obj = Instantiate(prefab, parent.transform);
            obj.name = "ClassOutfit";

            if (obj.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
            {
                outfit = obj;
                return true;
            }

            LogWarning(
                $"Class outfit prefab '{prefab.name}' is missing a SkinnedMeshRenderer and cannot be used for {unit.CharacterTemplate.DisplayName}."
            );

            Destroy(obj);
            return false;
        }

        private static GameObject InstantiatePart(
            GameObject prefab,
            GameObject parent,
            string name
        ) =>
            prefab == null
                ? null
                : TryInstantiatePrefab(prefab, parent.transform, name, "UnitAppearanceBrain");

        private SkinnedMeshRenderer CreatePlaceholderRenderer(
            CharacterInstance unit,
            GameObject parent
        )
        {
            var placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.transform.SetParent(parent.transform, worldPositionStays: false);

            // Explicitly ensure it's at local zero
            placeholder.transform.localPosition = Vector3.zero;
            placeholder.transform.localRotation = Quaternion.identity;

            placeholder.GetComponent<Renderer>().material.color =
                unit.CharacterTemplate.AccentColor1;

            return placeholder.AddComponent<SkinnedMeshRenderer>();
        }

        #endregion

        #region Bone Hierarchy and Rebinding

        /// <summary>
        /// Binds every part under <paramref name="root"/> to one canonical skeleton. The skeleton with the
        /// most bones wins; the others are rebound by bone name and removed once no mesh uses them.
        /// </summary>
        private void UnifyBoneHierarchies(GameObject root, UnitModelParts parts)
        {
            var allRoots = new List<Transform>();
            FindAllRootTransforms(root.transform, allRoots);

            if (allRoots.Count == 0)
            {
                parts.Armature = null;
                LogWarning(
                    $"UnifyBoneHierarchies: no skeleton root named 'root' or 'Armature' under '{root.name}'. Parts keep their own skeletons."
                );
                return;
            }

            var canonicalRoot = FindCanonicalBoneRoot(allRoots);
            var boneMap = BuildBoneMapping(canonicalRoot);
            RebindRendererBones(root, canonicalRoot, boneMap);
            GraftUnmatchedBones(allRoots, canonicalRoot, boneMap);
            RemoveDuplicateRoots(root, allRoots, canonicalRoot);
            parts.Armature = canonicalRoot;
        }

        /// <summary>
        /// Binds a single part (for example a new outfit) to the model's existing skeleton.
        /// </summary>
        private void AdoptIntoRig(GameObject instance, GameObject root, Transform canonicalRoot)
        {
            if (instance == null)
            {
                return;
            }

            if (canonicalRoot == null)
            {
                LogWarning(
                    $"AdoptIntoRig: '{instance.name}' keeps its own skeleton; the model has no shared one."
                );
                return;
            }

            var instanceRoots = new List<Transform>();
            FindAllRootTransforms(instance.transform, instanceRoots);

            var boneMap = BuildBoneMapping(canonicalRoot);
            RebindRendererBones(instance, canonicalRoot, boneMap);
            GraftUnmatchedBones(instanceRoots, canonicalRoot, boneMap);
            RemoveDuplicateRoots(root, instanceRoots, canonicalRoot);
        }

        private Transform FindCanonicalBoneRoot(List<Transform> allRoots)
        {
            return allRoots
                .OrderByDescending(r => r.GetComponentsInChildren<Transform>().Length)
                .First();
        }

        private Dictionary<string, Transform> BuildBoneMapping(Transform canonicalRoot)
        {
            var boneMap = new Dictionary<string, Transform>();
            BuildBoneMap(canonicalRoot, boneMap);
            return boneMap;
        }

        private void RebindRendererBones(
            GameObject root,
            Transform canonicalRoot,
            Dictionary<string, Transform> boneMap
        )
        {
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.bones == null || renderer.bones.Length == 0)
                {
                    renderer.rootBone = canonicalRoot;
                    continue;
                }

                var firstBone = renderer.bones[0];
                if (firstBone != null && IsDescendantOf(firstBone, canonicalRoot))
                {
                    continue; // already bound to the shared skeleton
                }

                RemapRendererBones(renderer, canonicalRoot, boneMap);
            }
        }

        /// <summary>
        /// Remaps each bone by name. Bones with no match keep their transform; GraftUnmatchedBones moves them next.
        /// </summary>
        private void RemapRendererBones(
            SkinnedMeshRenderer renderer,
            Transform canonicalRoot,
            Dictionary<string, Transform> boneMap
        )
        {
            var bones = renderer.bones;

            for (int i = 0; i < bones.Length; i++)
            {
                var bone = bones[i];
                if (bone == null)
                {
                    continue;
                }

                if (boneMap.TryGetValue(bone.name, out var mapped))
                {
                    bones[i] = mapped;
                }
            }

            renderer.bones = bones;
            renderer.rootBone = canonicalRoot;
        }

        /// <summary>
        /// Removes candidate skeleton roots that no mesh still uses. A root that still owns a bone
        /// referenced by a mesh (an unmatched bone) is kept.
        /// </summary>
        private void RemoveDuplicateRoots(
            GameObject root,
            List<Transform> candidateRoots,
            Transform canonicalRoot
        )
        {
            if (canonicalRoot.parent != root.transform)
            {
                canonicalRoot.SetParent(root.transform, true);
            }

            var referenced = new HashSet<Transform>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                foreach (var bone in smr.bones)
                {
                    if (bone != null)
                    {
                        referenced.Add(bone);
                    }
                }

                if (smr.rootBone != null)
                {
                    referenced.Add(smr.rootBone);
                }
            }

            foreach (var duplicate in candidateRoots)
            {
                if (duplicate == null || duplicate == canonicalRoot)
                {
                    continue;
                }

                if (duplicate.GetComponentsInChildren<Transform>(true).Any(referenced.Contains))
                {
                    LogWarning(
                        $"Kept skeleton '{duplicate.name}' on '{root.name}': one or more of its bones are still used by a mesh."
                    );
                    continue;
                }

                Destroy(duplicate.gameObject);
            }
        }

        /// <summary>
        /// Moves bones the shared skeleton doesn't have (such as hair) under the shared bone that matches
        /// their parent. World pose is kept, so the bind poses of the meshes that use them still hold, and
        /// anything below them moves with them.
        /// </summary>
        private void GraftUnmatchedBones(
            List<Transform> candidateRoots,
            Transform canonicalRoot,
            Dictionary<string, Transform> boneMap
        )
        {
            var moves = new List<(Transform bone, Transform sharedParent)>();

            foreach (var candidate in candidateRoots)
            {
                if (candidate == null || candidate == canonicalRoot)
                {
                    continue;
                }

                foreach (var bone in candidate.GetComponentsInChildren<Transform>(true))
                {
                    if (bone == candidate || bone.parent == null || boneMap.ContainsKey(bone.name))
                    {
                        continue;
                    }

                    if (boneMap.TryGetValue(bone.parent.name, out var sharedParent))
                    {
                        moves.Add((bone, sharedParent));
                    }
                }
            }

            foreach (var (bone, sharedParent) in moves)
            {
                bone.SetParent(sharedParent, worldPositionStays: true);
            }
        }

        private void FindAllRootTransforms(Transform parent, List<Transform> results)
        {
            foreach (Transform child in parent)
            {
                // Skip weapon and shield gameobjects - they have their own bone hierarchies
                var childNameLower = child.name.ToLower();
                if (childNameLower.Contains("_weapon") || childNameLower.Contains("_shield"))
                {
                    continue;
                }

                if (
                    childNameLower == "root"
                    || childNameLower == "armature"
                    || childNameLower.StartsWith("root.")
                )
                {
                    results.Add(child);
                }
                else if (!child.GetComponent<SkinnedMeshRenderer>())
                {
                    // Keep searching if this isn't a renderer (don't search into mesh objects)
                    FindAllRootTransforms(child, results);
                }
            }
        }

        private bool IsDescendantOf(Transform child, Transform potentialAncestor)
        {
            var current = child;
            while (current != null)
            {
                if (current == potentialAncestor)
                {
                    return true;
                }

                current = current.parent;
            }

            return false;
        }

        private void BuildBoneMap(Transform bone, Dictionary<string, Transform> map)
        {
            if (bone == null)
            {
                return;
            }

            map[bone.name] = bone;

            foreach (Transform child in bone)
            {
                BuildBoneMap(child, map);
            }
        }

        /// <summary>
        /// Resolves a Humanoid avatar for the root animator from the rig's own prefabs
        /// (the avatar generated by each model's Humanoid importer). Humanoid clips
        /// retarget through muscle space, so shared class animations play correctly
        /// on any Humanoid rig — no shared avatar asset is needed.
        /// </summary>
        private Avatar ResolveHumanoidAvatar(GameObject root, Animator rootAnimator)
        {
            var childAnimators = root.GetComponentsInChildren<Animator>(true);
            foreach (var child in childAnimators)
            {
                if (
                    child != null
                    && child != rootAnimator
                    && child.avatar != null
                    && child.avatar.isHuman
                )
                {
                    return child.avatar;
                }
            }

            LogWarning(
                $"ResolveHumanoidAvatar: no Humanoid avatar found on '{root.name}'. "
                    + "Animations will not retarget — import the model rigs with Animation Type = Humanoid."
            );
            return null;
        }
        #endregion
    }
}
