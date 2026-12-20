using UnityEngine;

namespace Turnroot.Gameplay.Brain
{
    /// <summary>
    /// Handles cursor visual updates and cleanup operations.
    /// </summary>
    public partial class CursorBrain
    {
        #region Visual Updates

        private void UpdateCursorVisualPosition(Vector2Int position)
        {
            if (_cursorInstance == null || _currentMap == null)
            {
                return;
            }

            var worldPosition = _currentMap.GetTerrainAdjustedWorldPosition(position);
            worldPosition.y = 0f;
            _cursorInstance.transform.position = worldPosition + CursorOffset;
        }

        private void CleanupCursor()
        {
            if (_cursorInstance != null)
            {
                Destroy(_cursorInstance);
                _cursorInstance = null;
            }

            IsInitialized = false;
            _currentMap = null;
            _allowedPositions = null;
            _currentPositionIndex = -1;
            _currentContext = CursorContext.None;
            CursorPosition = null;
        }

        #endregion
    }
}
