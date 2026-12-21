using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>What a mesh in a unit outfit is.</summary>
    public enum OutfitPart
    {
        Body,
        Hat,
    }

    /// <summary>
    /// Tags a SkinnedMeshRenderer in an outfit prefab as the body or a hat. Every mesh in an outfit gets one,
    /// and exactly one of them is the Body. The unit's renderer and class tinting use the Body.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public class UnitOutfitPart : MonoBehaviour
    {
        public OutfitPart Part = OutfitPart.Body;
    }
}
