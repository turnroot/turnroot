#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Turnroot.EditorTools
{
    /// <summary>
    /// Help window for artists and designers. Explains how to import, name, and assemble units and
    /// mounts so they work at runtime. Window > Turnroot > Help > Character Setup.
    /// </summary>
    public class CharacterSetupHelpWindow : EditorWindow
    {
        private Vector2 _scroll;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _bodyStyle;

        private static readonly (string Title, string[] Lines)[] Sections =
        {
            (
                "1. What a unit is made of",
                new[]
                {
                    "- Body outfit: the class outfit in battle. The NonBattleOutfitPrefab in the hub, or in battle when the class has no outfit.",
                    "- Head and hands: HeadAndHandsPrefab. Every unit has one.",
                    "- Hair: HairPrefab. Unique characters only. Generic units never get hair.",
                    "- Hat: not a separate slot. It's a SkinnedMeshRenderer inside the class outfit prefab, on the same rig, tagged Hat.",
                    "- Weapons and shields: attached at runtime to the hand and arm set on each WeaponType.",
                    "- Mounts: MountPrefab on the class, with its own controller and rider seat.",
                }
            ),
            (
                "2. Importing humanoid units",
                new[]
                {
                    "- Animation Type: Humanoid for every body, head, hair, outfit, non-battle outfit, and avatar model.",
                    "- Avatar Definition: Copy From Other Avatar, with Source set to Universal Detailed Human Avatar. Existing units can keep Create From This Model if their humanoid bone names match.",
                    "- Click Configure. Every required bone must be mapped, and the rig must be in T-pose (use Pose > Enforce T-Pose if not).",
                    "- Leave Optimize Game Objects and Strip Bones off on the Rig tab, so non-humanoid bones (hair, ears, jaw, tongue) stay in the prefab as extra transforms.",
                    "- Every part of one unit (body, head, hair, hat) must come from the same base rig, so the shared bones rest in the same places.",
                }
            ),
            (
                "3. Bone names",
                new[]
                {
                    "- The skeleton root must be named root or Armature (not case-sensitive; root.x also works). Without it, each part keeps its own skeleton and animation fails.",
                    "- Humanoid bones (Hips, Spine, Head, arms, legs, fingers) must use the names of the universal avatar.",
                    "- Hair and other extra bones: prefix them (for example Hair_L) and parent them under a humanoid bone, usually Head. They are grafted into the body rig at spawn, so the duplicate skeleton is removed.",
                    "- A hair mesh's bind pose must match the body's Head and Neck rest positions. Export hair from the same base rig as the body.",
                    "- Chain root names in CharacterData.ProceduralBoneChains must match the bone names exactly.",
                    "- Tongue and facial bones: in Auto Rig Pro, mark the tongue bones as custom bones for export before exporting the FBX, or they won't be in the FBX at all. The jaw is c_jawbone.x. Once they're in the FBX, they stay in the prefab as long as the Rig tab settings above are off.",
                }
            ),
            (
                "4. Class outfits and hats",
                new[]
                {
                    "- The class outfit prefab needs at least one SkinnedMeshRenderer.",
                    "- Put the UnitOutfitPart component on every mesh in the outfit. Set Part to Body on the body mesh and Hat on each hat. Exactly one Body per outfit. Non-battle outfits get the same tags.",
                    "- It must not contain a Hair renderer. Hair belongs in the unit's HairPrefab.",
                    "- Every SkinnedMeshRenderer in the class outfit, body and hat, must include these blendshapes: ChestSize, WaistSize, HipSize, ThighThickness, ArmThickness, NeckThickness.",
                    "- The code also sets a Fixes blendshape to 100. A mesh without Fixes logs a warning and skips it.",
                    "- A hat is another SkinnedMeshRenderer in the class outfit. It can have its own material slot, and it gets the unit's colors.",
                    "- Pronoun overrides in PronounClassModelPrefabs are optional. Set ClassModelPrefab for every class that has an outfit.",
                    "- Blendshape weights from the unit's CharacterData are applied to every outfit mesh on every spawn.",
                }
            ),
            (
                "5. Weapons and shields",
                new[]
                {
                    "- Weapon prefab: origin at the grip. It's attached with zero offset to the hand bone.",
                    "- On each WeaponType set Weapon Hand (Left or Right) and Shield Arm (Left or Right).",
                    "- WeaponType also needs Unmounted Set, Riding Set, and Flying Set. All three are required.",
                    "- Units with a shield and no weapon use ShieldOnlyArm in GameplayGeneralSettings.",
                    "- Two-handed weapons need both hands posed in the animation set. The code doesn't use IK for them.",
                }
            ),
            (
                "6. Animation sets",
                new[]
                {
                    "- Create a UnitAnimationSet asset with Idle (one or more clips, one is picked at random), Walk, and an optional Run.",
                    "- Run is only used by the avatar, during hub traversal (left-stick click toggles it). Other units fall back to Walk.",
                    "- Clips must be Humanoid, looping, and in place. Bake root motion out of the clip.",
                    "- Unarmed sets live in GameplayGeneralSettings: UnarmedAnimationSet, UnarmedRidingSet, and UnarmedFlyingSet.",
                    "- Hub units hold no weapons, shields, or mounts. They always use UnarmedAnimationSet.",
                }
            ),
            (
                "7. The humanoid base controller (UniversalHumanoidController)",
                new[]
                {
                    "- One controller is shared by every humanoid unit. Each unit gets its own override at runtime.",
                    "- Locomotion parameters: Moving and Running (Bool). The battle code drives them.",
                    "- Combat parameters: Combat, Defending, UnitIsHurt, UnitHasRangedWeapon, UnitCritical, and UnitKills (Bool). UnitAttacks, UnitTakesDamage, and UnitKilled (Trigger). The battle code drives these; artists only author the transitions.",
                    "- Base Layer states: Idle, Walk, and Run. Each uses a placeholder clip named exactly Idle, Walk, or Run.",
                    "- Combat substate: Combat enters it. Each exchange ends inside the substate (Idle or IdleHurt), and Combat going false returns the unit to base Idle.",
                    "- Transitions: Idle to Walk and Walk to Idle use Moving. Walk to Run and Run to Walk use Running. Run to Idle uses Moving (false). Turn off Has Exit Time and use a blend of about 0.2s. Optionally add Idle to Run (Moving and Running both true) to skip the walk blip when starting to run.",
                    "- Upper Body Attacks layer: assign UpperBodyMask to it. To edit the mask, set its Use skeleton from field to the universal avatar, then tick bones in its Transform list. Body, head, arms, and fingers are on. Root, legs, and IK are off. Facial and tongue bones stay off, so attacks don't move the face. Base-layer clips (idle and walk) still drive facial bones, since the base layer has no mask. The layer stays empty until combat animation exists.",
                    "- Assign the controller to GameplayGeneralSettings > UnitHumanoidController.",
                }
            ),
            (
                "8. Mounts",
                new[]
                {
                    "- Import mounts as Generic (not Humanoid). Keep one skeleton per mount. Generic clips bind to bones by path from the mount's Animator root, so the clips must come from the same skeleton.",
                    "- Ground mounts (2 or 4 legs) share one base controller with Idle and Walk states. Each mount gets its own Animator Override Controller that points at its clips.",
                    "- Flying mounts get their own base controller, also with Idle and Walk states. Walk is the flight loop.",
                    "- Class > Identity: set MountPrefab, MountAnimator (the mount's override controller), and MountOffset (the rider's seat).",
                    "- The rider is still humanoid. It uses the base controller with its mounted set (riding or flying). Its Idle is the seated pose, and its Walk plays while the mount walks. Mounts only appear in battle.",
                }
            ),
            (
                "9. Height",
                new[]
                {
                    "- Set HeightCm on each CharacterData (50 to 300 cm, default 170).",
                    "- Set ReferenceHeightCm in GameplayGeneralSettings > Unit Body to your rig's real standing height. Each model scales by HeightCm divided by that value.",
                }
            ),
            (
                "10. Warnings and what they mean",
                new[]
                {
                    "- ResolveHumanoidAvatar: no Humanoid avatar. Import the model with Animation Type set to Humanoid.",
                    "- UnifyBoneHierarchies: no skeleton root. Rename the root bone to root or Armature.",
                    "- Kept skeleton ... still used by a mesh. A bone couldn't be grafted, so its parent isn't a humanoid bone. Parent it under one.",
                    "- UnitAnimationDriver: no UnitHumanoidController. Assign it in GameplayGeneralSettings.",
                    "- UnitAnimationDriver: a set has no Walk clip. Assign one; until then the unit uses the empty placeholder and doesn't animate.",
                    "- UnitAnimationResolver: has no ... animation set. The weapon type is missing a set, so the unarmed set plays.",
                    "- CreateModelForUnit: the outfit has no mesh tagged Body. Tag one mesh Body (UnitOutfitPart). Until then the unit uses its head renderer.",
                    "- CreateOutfitMesh: no outfit prefab. Assign a ClassModelPrefab or a NonBattleOutfitPrefab.",
                }
            ),
        };

        [MenuItem("Window/Turnroot/Help/Character Setup")]
        public static void ShowWindow()
        {
            var window = GetWindow<CharacterSetupHelpWindow>("Character Setup");
            window.minSize = new Vector2(640, 420);
            window.Show();
        }

        private void OnGUI()
        {
            EnsureStyles();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.LabelField("Character Setup", _titleStyle);

            foreach (var (title, lines) in Sections)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField(title, _sectionStyle);

                foreach (var line in lines)
                {
                    EditorGUILayout.LabelField(line, _bodyStyle);
                }
            }

            EditorGUILayout.EndScrollView();
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 16,
                margin = new RectOffset(0, 0, 10, 10),
            };

            _sectionStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                margin = new RectOffset(0, 0, 8, 4),
                normal = { textColor = new Color(1f, 0.85f, 0.4f) },
            };

            _bodyStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                wordWrap = true,
                margin = new RectOffset(10, 10, 2, 6),
            };
        }
    }
}
#endif
