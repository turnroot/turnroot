using System.Collections.Generic;
using Turnroot.UI.Components.Battle.BattleOverlays;
using UnityEngine;

namespace Turnroot.Gameplay.Combat.FundamentalComponents.Battles
{
    public partial class BattleContext : MonoBehaviour
    {
        public Dictionary<string, UnitOverlayPlane[]> UnitOverlayPlanes { get; private set; } =
            new();
    }
}
