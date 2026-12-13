using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.MapEffects;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.InspectorMap
{
    /// <summary>Independent reversible art layers following the existing field front.</summary>
    public sealed class InspectorMapVisuals
    {
        private GameObject root;
        private Tilemap floor;
        private readonly List<Tile> tiles = new List<Tile>();
        private readonly List<SpriteRenderer> props = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> raisedProps = new List<SpriteRenderer>();
        private readonly List<Vector3Int> cells = new List<Vector3Int>();
        private readonly List<bool> visible = new List<bool>();
        private readonly BossMapThemeController theme;
        private bool wasTransitioning = true;
        private readonly Color floorColor;
        private int lastIndex = int.MinValue;
        public GameObject Root => root;
        public Material Material { get; }
        public int SortingLayer { get; }
        public int PlateOrder { get; }

        public InspectorMapVisuals(Transform owner, MapBounds bounds, BossMapThemeController themes, InspectorMapArt art, Color? groundTint = null)
        {
            floorColor = groundTint ?? Color.white;
            theme = themes;
            var reference = bounds.GetComponentInChildren<TilemapRenderer>();
            Material = art.spriteMaterial != null ? art.spriteMaterial : reference != null ? reference.sharedMaterial : null;
            SortingLayer = reference != null ? reference.sortingLayerID : 0;
            var baseOrder = reference != null ? reference.sortingOrder : -100;
            PlateOrder = baseOrder + 13; // 보스 필드의 어두운 덮개(+11) 위(#636)
            root = new GameObject("InspectorObservationVisuals", typeof(Grid)); root.transform.SetParent(owner, false);
            var ground = new GameObject("ObservationGround", typeof(Tilemap), typeof(TilemapRenderer));
            ground.transform.SetParent(root.transform, false); ground.transform.position = bounds.WorldArea.min;
            floor = ground.GetComponent<Tilemap>();
            var renderer = ground.GetComponent<TilemapRenderer>(); renderer.sharedMaterial = Material;
            renderer.sortingLayerID = SortingLayer; renderer.sortingOrder = baseOrder + 2;
            foreach (var sprite in art.ground)
            {
                var tile = ScriptableObject.CreateInstance<Tile>(); tile.hideFlags = HideFlags.DontSave;
                tile.sprite = sprite; tile.flags = TileFlags.None; tile.colliderType = Tile.ColliderType.None;
                tiles.Add(tile);
            }
            var area = bounds.WorldArea;
            for (var y = 0; y < Mathf.CeilToInt(area.height); y++) for (var x = 0; x < Mathf.CeilToInt(area.width); x++)
            {
                var cell = new Vector3Int(x, y, 0);
                // Source images use top-left origin; Unity cells use bottom-left.
                floor.SetTile(cell, tiles[(15 - y % 16) * 16 + x % 16]); floor.SetColor(cell, Color.clear);
                cells.Add(cell); visible.Add(false);
            }
            var center = bounds.PlayableArea.center;
            void Prop(string name, Sprite sprite, float x, float y, bool tall = false, bool flip = false)
            {
                var point = center + new Vector2(x, y);
                if (!bounds.PlayableArea.Contains(point)) return;
                var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.transform.position = point;
                var view = go.AddComponent<SpriteRenderer>(); view.sprite = sprite; view.sharedMaterial = Material;
                view.sortingLayerID = SortingLayer; view.sortingOrder = tall ? baseOrder + 19 : baseOrder + 12;
                view.spriteSortPoint = SpriteSortPoint.Pivot; view.flipX = flip; view.enabled = false; props.Add(view);
                if (tall) raisedProps.Add(view);
            }
            // Large silhouettes occupy the outer five-unit strip, leaving the inner rectangle open.
            var edgeX = bounds.PlayableArea.width * .5f - 2.5f;
            var north = bounds.PlayableArea.height * .5f - 6f;
            var south = -bounds.PlayableArea.height * .5f + 1.5f;
            Prop("CrescentObservationArch", art.crescentArch, -edgeX, .5f, true);
            Prop("BrokenEyeShrine", art.eyeShrine, edgeX, 1f, true);
            Prop("LeftCanopy", art.treeA, -edgeX, north, true);
            Prop("RightCanopy", art.treeB, edgeX, north, true);
            Prop("LowerLeftCanopy", art.treeB, -edgeX, south, true);
            Prop("LowerRightCanopy", art.treeA, edgeX, south, true);
            Prop("EyeStoneWest", art.eyeStone, -edgeX + 1, -2);
            Prop("EyeStoneSouthEast", art.eyeStone, edgeX - 1, south + 2);
            Prop("ArchFern", art.fern, -edgeX + 1, .5f);
            Prop("ShrineFern", art.fern, edgeX - 1, 1f);
            Prop("ArcNorthWest", art.pavingArc, -3.9f, 1.4f);
            Prop("ArcSouthEast", art.pavingArc, 3.3f, -1.2f, false, true);
            Prop("RootWest", art.root, -edgeX + 1, .5f);
            Prop("RootEast", art.root, edgeX - 1, 1f, false, true);
            // Small passable groups outside the central dodge area; no decorative mushrooms (#561).
            var random = new System.Random(549);
            var play = bounds.PlayableArea;
            for (var i = 0; i < 36; i++)
            {
                var x = Mathf.Lerp(play.xMin + 1.5f, play.xMax - 1.5f, (float)random.NextDouble()) - center.x;
                var y = Mathf.Lerp(play.yMin + 1.5f, play.yMax - 1.5f, (float)random.NextDouble()) - center.y;
                if (Mathf.Abs(x) < 6 && Mathf.Abs(y) < 4) continue;
                var choices = new[] { art.moss, art.leaves, art.fern, art.rubble, art.stump };
                var sprite = choices[i % choices.Length];
                // Stumps read as solid objects even without colliders; keep them on the outer line too.
                if (sprite == art.stump && Mathf.Abs(x) < play.width * .5f - 3 && Mathf.Abs(y) < play.height * .5f - 3) continue;
                Prop("LowGroup_" + i, sprite, x, y);
            }
        }

        public void Refresh(bool force = false)
        {
            if (root == null || theme == null) return;
            if (!force && !wasTransitioning && !theme.IsTransitioning && lastIndex == theme.ActiveThemeIndex) return;
            for (var i = 0; i < cells.Count; i++)
            {
                var show = theme.IsThemeVisibleAt(1, floor.GetCellCenterWorld(cells[i]));
                if (show != visible[i]) { visible[i] = show; floor.SetColor(cells[i], show ? floorColor : Color.clear); }
            }
            foreach (var prop in props) if (prop != null) prop.enabled = theme.IsThemeVisibleAt(1, prop.transform.position);
            lastIndex = theme.ActiveThemeIndex; wasTransitioning = theme.IsTransitioning;
        }

        /// <summary>#552 Hunter mode: the whole arena is the platform map, so no boss-theme mask applies.</summary>
        public void ShowAll()
        {
            if (root == null) return;
            for (var i = 0; i < cells.Count; i++)
            {
                if (visible[i]) continue;
                visible[i] = true; floor.SetColor(cells[i], floorColor);
            }
            foreach (var prop in props) if (prop != null) prop.enabled = true;
        }

        public bool CanPlaceSensor(Vector2 point)
        {
            foreach (var prop in raisedProps)
            {
                if (prop == null) continue;
                var nearest = prop.bounds.ClosestPoint(new Vector3(point.x, point.y, prop.bounds.center.z));
                if (Vector2.Distance(point, nearest) <= InspectorPlateBoost.Radius) return false;
            }
            return true;
        }

        public void Destroy()
        {
            if (root != null) { root.SetActive(false); Dispose(root); root = null; }
            foreach (var tile in tiles) if (tile != null) Dispose(tile);
            tiles.Clear(); props.Clear(); raisedProps.Clear(); cells.Clear(); visible.Clear();
        }

        private static void Dispose(UnityEngine.Object value)
        { if (Application.isPlaying) UnityEngine.Object.Destroy(value); else UnityEngine.Object.DestroyImmediate(value); }
    }
}
