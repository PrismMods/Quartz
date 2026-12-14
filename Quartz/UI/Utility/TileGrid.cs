using UnityEngine;
using UnityEngine.UI;
namespace Quartz.UI.Utility;
// Equal tiles in as many columns as the width holds.
internal sealed class TileGrid : MonoBehaviour {
    private const float Gap = 8f;
    private GridLayoutGroup grid;
    private float minTileWidth, tileHeight, rightInset;
    private int maxColumns;
    private float lastWidth = -1f;
    internal static RectTransform Create(Transform parent, float minTileWidth, float tileHeight, int maxColumns, float rightInset = 0f) {
        GameObject obj = new("Tiles");
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        // The grid reports its current columns as a minimum width, which would keep it from ever shrinking.
        LayoutElement le = obj.AddComponent<LayoutElement>();
        le.minWidth = 0f;
        le.preferredWidth = 0f;
        le.flexibleWidth = 1f;
        TileGrid tiles = obj.AddComponent<TileGrid>();
        tiles.minTileWidth = minTileWidth;
        tiles.tileHeight = tileHeight;
        tiles.maxColumns = maxColumns;
        tiles.rightInset = rightInset;
        tiles.grid = obj.AddComponent<GridLayoutGroup>();
        tiles.grid.spacing = new Vector2(Gap, Gap);
        tiles.grid.padding = new RectOffset(0, Mathf.RoundToInt(rightInset), 0, 0);
        tiles.grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        tiles.grid.constraintCount = maxColumns;
        tiles.grid.cellSize = new Vector2(minTileWidth, tileHeight);
        return rect;
    }
    private void OnEnable() => Fit();
    private void OnRectTransformDimensionsChange() => Fit();
    private void Fit() {
        if(grid == null) return;
        float width = ((RectTransform)transform).rect.width - rightInset;
        if(width <= 1f || Mathf.Approximately(width, lastWidth)) return;
        lastWidth = width;
        int columns = Mathf.Clamp(Mathf.FloorToInt((width + Gap) / (minTileWidth + Gap)), 1, maxColumns);
        grid.constraintCount = columns;
        grid.cellSize = new Vector2((width - (Gap * (columns - 1))) / columns, tileHeight);
    }
}
