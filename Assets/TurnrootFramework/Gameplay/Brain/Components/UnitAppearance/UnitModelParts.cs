using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// The parts of one spawned unit model. Visual code uses these references instead of searching
    /// by object name, and owns the outfit material clones made for this model.
    /// </summary>
    public class UnitModelParts : MonoBehaviour
    {
        /// <summary>True for the class battle outfit; false for the non-battle (hub) outfit.</summary>
        public bool UseBattleOutfit = true;

        /// <summary>True when <see cref="Outfit"/> is the class outfit, which receives class tinting.</summary>
        public bool OutfitIsClass;

        public GameObject Outfit;
        public GameObject HeadAndHands;
        public GameObject Hair;

        /// <summary>The skeleton root every part is bound to. Null when the parts share no skeleton.</summary>
        public Transform Armature;

        /// <summary>Root scale before the character's height is applied (set by the caller, e.g. ModelsScale).</summary>
        public Vector3 BaseScale = Vector3.one;

        /// <summary>Height ratio applied on top of <see cref="BaseScale"/>.</summary>
        public float HeightScale = 1f;

        private readonly Dictionary<Material, Material> _outfitClones = new();

        public IEnumerable<SkinnedMeshRenderer> OutfitRenderers =>
            Outfit != null
                ? Outfit.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                : Enumerable.Empty<SkinnedMeshRenderer>();

        /// <summary>The outfit mesh tagged as the Body. Null when no outfit mesh is tagged Body.</summary>
        public SkinnedMeshRenderer GetBodyRenderer() =>
            OutfitRenderers.FirstOrDefault(r =>
                r.TryGetComponent<UnitOutfitPart>(out var part) && part.Part == OutfitPart.Body
            );

        public SkinnedMeshRenderer GetHeadRenderer() =>
            HeadAndHands != null
                ? HeadAndHands.GetComponentInChildren<SkinnedMeshRenderer>(true)
                : null;

        public Material GetOrCreateOutfitClone(Material source, string name)
        {
            if (!_outfitClones.TryGetValue(source, out var clone) || clone == null)
            {
                clone = new Material(source) { name = name };
                _outfitClones[source] = clone;
            }

            return clone;
        }

        public void ReleaseOutfitClones()
        {
            foreach (var clone in _outfitClones.Values)
            {
                if (clone != null)
                {
                    Destroy(clone);
                }
            }

            _outfitClones.Clear();
        }

        private void OnDestroy() => ReleaseOutfitClones();
    }
}
