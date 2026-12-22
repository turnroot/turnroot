using System.Collections.Generic;
using Turnroot.Gameplay.Brain.Components.Battle;
using Turnroot.Gameplay.Maps;
using Turnroot.GameSettings;
using Turnroot.Utilities;
using UnityEngine;
using GameplayPlayerSettings = Turnroot.Gameplay.PlayerSettings.GameplayPlayerSettings;

namespace Turnroot.Gameplay.Brain
{
    public partial class BattleBrain
    {
        private static readonly int BorderWidthId = Shader.PropertyToID("_BorderWidth");
        private static readonly int BorderColorId = Shader.PropertyToID("_BorderColor");

        private readonly List<GameObject> _battleGridBorders = new();

        // Created lazily: Unity objects can't be constructed in a MonoBehaviour field initializer.
        private MaterialPropertyBlock _battleGridBorderBlock;
        private bool _battleGridUnitSelected;

        private void HandleBattleMapReadyForBorders(MapGrid mapGrid)
        {
            ClearBattleGridBorders();

            var prefab = GamewideUiSettings.Instance?.BattleGridBorderPrefab;
            if (prefab == null)
            {
                "BattleBrain: BattleGridBorderPrefab is not set in GamewideUiSettings".LogWarning();
                return;
            }
            if (mapGrid == null)
            {
                return;
            }

            foreach (var point in mapGrid.GetAllGridPoints())
            {
                var position = mapGrid.GetTerrainAdjustedWorldPosition(point.CoordinatesInt);
                position.y = 0f;
                // The prefab is an upright Quad; lay it flat so its bounds are measured on XZ.
                var border = Instantiate(prefab, position, Quaternion.Euler(90f, 0f, 0f));
                if (!FitBorderToTile(border, position, mapGrid.GridScale))
                {
                    Destroy(border);
                    continue;
                }
                _battleGridBorders.Add(border);
            }

            ApplyBattleGridBorderStyle();
            ApplyBattleGridVisibility();
        }

        /// <summary>
        /// Scales the border so its XZ bounds match one tile, centered on the tile's position.
        /// </summary>
        private static bool FitBorderToTile(GameObject border, Vector3 tileCenter, float tileSize)
        {
            var renderer = border.GetComponentInChildren<Renderer>();
            if (renderer == null || renderer.bounds.size.x <= 0f || renderer.bounds.size.z <= 0f)
            {
                "BattleBrain: BattleGridBorderPrefab needs a Renderer with non-zero XZ size".LogWarning();
                return false;
            }

            var bounds = renderer.bounds;
            var pivotToCenter = bounds.center - border.transform.position;
            var factor = new Vector3(tileSize / bounds.size.x, 1f, tileSize / bounds.size.z);

            // The border is rotated flat, so world Z corresponds to local Y.
            border.transform.localScale = Vector3.Scale(
                border.transform.localScale,
                new Vector3(factor.x, factor.z, 1f)
            );
            border.transform.position = tileCenter - Vector3.Scale(pivotToCenter, factor);
            return true;
        }

        private void HandleBattleGridSettingsChanged()
        {
            ApplyBattleGridBorderStyle();
            ApplyBattleGridVisibility();
        }

        private void HandleBattleGridPlayerTurnStateChanged(PlayerTurnStates state)
        {
            var unitSelected =
                state
                    is not (
                        PlayerTurnStates.Inactive
                        or PlayerTurnStates.NoUnitSelected
                        or PlayerTurnStates.UnitTurnEnded
                    );
            if (_battleGridUnitSelected == unitSelected)
            {
                return;
            }
            _battleGridUnitSelected = unitSelected;
            ApplyBattleGridVisibility();
        }

        private void ApplyBattleGridVisibility()
        {
            var setting = _brain.gamewideContextBrain.PlayerSettings.BattleGridSetting;
            var visible = setting switch
            {
                GameplayPlayerSettings.BattleGridDisplay.AlwaysOn => true,
                GameplayPlayerSettings.BattleGridDisplay.AlwaysOff => false,
                _ => _battleGridUnitSelected,
            };

            foreach (var border in _battleGridBorders)
            {
                if (border == null)
                {
                    continue;
                }
                foreach (var renderer in border.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.enabled = visible;
                }
            }
        }

        /// <summary>Pushes the current BattleGridStyle into every border's shader properties.</summary>
        private void ApplyBattleGridBorderStyle()
        {
            var style = _brain.gamewideContextBrain.PlayerSettings.BattleGridStyle;
            var (width, color, alpha) = GetBattleGridBorderParams(style);

            _battleGridBorderBlock ??= new MaterialPropertyBlock();

            _battleGridBorderBlock.SetFloat(BorderWidthId, width);
            _battleGridBorderBlock.SetColor(
                BorderColorId,
                new Color(color.r, color.g, color.b, alpha)
            );
            _battleGridBorderBlock.SetFloat(
                "_Shimmer",
                GamewideUiSettings.Instance.ShimmerGridBorders
            );

            foreach (var border in _battleGridBorders)
            {
                if (border == null)
                {
                    continue;
                }
                foreach (var renderer in border.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.SetPropertyBlock(_battleGridBorderBlock);
                }
            }
        }

        private static (float width, Color color, float alpha) GetBattleGridBorderParams(
            GameplayPlayerSettings.BattleGridDisplayStyle style
        ) =>
            style switch
            {
                GameplayPlayerSettings.BattleGridDisplayStyle.Bold => (
                    2f,
                    GamewideUiSettings.Instance.GridBorderColor,
                    0.75f
                ),
                GameplayPlayerSettings.BattleGridDisplayStyle.Intense => (
                    3f,
                    GamewideUiSettings.Instance.GridBorderColor,
                    1f
                ),
                _ => (1f, GamewideUiSettings.Instance.GridBorderColor, 0.4f),
            };

        private void ClearBattleGridBorders()
        {
            foreach (var border in _battleGridBorders)
            {
                if (border != null)
                {
                    Destroy(border);
                }
            }
            _battleGridBorders.Clear();
            _battleGridUnitSelected = false;
        }
    }
}
