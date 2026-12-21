using Turnroot.GameSettings;
using Turnroot.Gameplay.Brain;
using UnityEngine;

namespace Turnroot.Gameplay.Objects.Components
{
    /// <summary>Which side of the body an item is held or worn on.</summary>
    public enum BodySide
    {
        Left,
        Right,
    }

    /// <summary>
    /// Defines a weapon type with its properties including name, icon, and triangle position.
    /// </summary>
    [CreateAssetMenu(
        fileName = "WeaponType",
        menuName = "Turnroot/Game Settings/Gameplay/Weapon Type"
    )]
    [System.Serializable]
    public class WeaponType : ScriptableObject
    {
        [SerializeField]
        private string _name;

        [SerializeField]
        private Sprite _icon;

        [SerializeField]
        private string _id;

        [SerializeField]
        private bool _isMagic;

        [Header("Unit Animation")]
        [SerializeField]
        private BodySide _weaponHand = BodySide.Right;

        [SerializeField]
        private BodySide _shieldArm = BodySide.Left;

        [SerializeField]
        private UnitAnimationSet _unmountedSet;

        [SerializeField]
        private UnitAnimationSet _ridingSet;

        [SerializeField]
        private UnitAnimationSet _flyingSet;

        [HideInInspector]
        [SerializeField]
        private TrianglePosition _trianglePosition;

        public string Name
        {
            get => _name;
            set => _name = value;
        }

        public Sprite Icon
        {
            get => _icon;
            set => _icon = value;
        }

        public string Id
        {
            get => _id;
            set => _id = value;
        }

        public bool IsMagic
        {
            get => _isMagic;
            set => _isMagic = value;
        }

        public TrianglePosition TrianglePosition
        {
            get
            {
                var settings = GameplayGeneralSettings.Instance;
                if (settings != null && !string.IsNullOrEmpty(Id))
                {
                    var pos = settings.GetWeaponTrianglePosition(Id);
                    return new TrianglePosition(pos);
                }
                return new TrianglePosition(TrianglePositionEnum.NotOnTriangle);
            }
            set => _trianglePosition = value;
        }

        public BodySide WeaponHand
        {
            get => _weaponHand;
            set => _weaponHand = value;
        }

        /// <summary>The arm the shield is worn on when this weapon type is equipped.</summary>
        public BodySide ShieldArm
        {
            get => _shieldArm;
            set => _shieldArm = value;
        }

        public UnitAnimationSet UnmountedSet
        {
            get => _unmountedSet;
            set => _unmountedSet = value;
        }

        public UnitAnimationSet RidingSet
        {
            get => _ridingSet;
            set => _ridingSet = value;
        }

        public UnitAnimationSet FlyingSet
        {
            get => _flyingSet;
            set => _flyingSet = value;
        }

        public override string ToString() => Name;
    }
}
