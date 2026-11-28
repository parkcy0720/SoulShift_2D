using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.HunterRuins
{
    /// <summary>유적 화면을 그릴 때 쓰는 기존 맵의 렌더 기준(재질·정렬 레이어·바닥 정렬 순서).</summary>
    public readonly struct HunterRuinsSorting
    {
        public readonly Material Material;
        public readonly int LayerId;
        public readonly int BaseOrder;

        public HunterRuinsSorting(Material material, int layerId, int baseOrder)
        {
            Material = material; LayerId = layerId; BaseOrder = baseOrder;
        }

        public int GroundOrder => BaseOrder + 2;
        public int FloorOrder => BaseOrder + 12;
        /// <summary>낮게 지나갈 수 있는 소품(숲 맵의 지나가는 소품과 같은 -50).</summary>
        public int LowOrder => BaseOrder + 50;
        /// <summary>공격 예고 문양·폭발: 바닥 소품 위, 캐릭터·적·투사체 아래.</summary>
        public int GlyphOrder => BaseOrder + 60;
        /// <summary>막는 구조물은 캐릭터와 같은 순서(0)로 Y 정렬해 캐릭터가 앞뒤로 지나가게 한다.</summary>
        public int TallOrder => 0;
    }

    /// <summary>
    /// 마력 유적 화면 한 벌: 연결 바닥 필드, 승인 시안 배치의 소품과 마력 배선, 막는 구조물의 충돌체.
    /// 전부 owner 아래 하나의 루트에 만들고 <see cref="Destroy"/> 한 번으로 모두 지운다. 공격 예고 문양은 여기에 없다(효과가 따로 만들고 지운다).
    /// </summary>
    public sealed class HunterRuinsVisuals
    {
        private GameObject root;
        private readonly List<Tile> tiles = new List<Tile>();
        private readonly List<GameObject> solids = new List<GameObject>();

        public GameObject Root => root;
        public int PropCount { get; private set; }
        public int ColliderCount { get; private set; }
        public IReadOnlyList<GameObject> SolidObjects => solids;

        public HunterRuinsVisuals(Transform owner, Rect worldArea, Rect playableArea, HunterRuinsArt art, HunterRuinsSorting sorting)
        {
            root = new GameObject("HunterRuinsVisuals", typeof(Grid));
            root.transform.SetParent(owner, false);
            BuildGround(worldArea, art, sorting);
            BuildProps(playableArea, art, sorting);
        }

        private void BuildGround(Rect worldArea, HunterRuinsArt art, HunterRuinsSorting sorting)
        {
            var go = new GameObject("RuinsGround", typeof(Tilemap), typeof(TilemapRenderer));
            go.transform.SetParent(root.transform, false);
            var origin = new Vector3(Mathf.Floor(worldArea.xMin), Mathf.Floor(worldArea.yMin), 0f);
            go.transform.position = origin;
            var map = go.GetComponent<Tilemap>();
            var renderer = go.GetComponent<TilemapRenderer>();
            renderer.sharedMaterial = sorting.Material;
            renderer.sortingLayerID = sorting.LayerId;
            renderer.sortingOrder = sorting.GroundOrder;
            foreach (var sprite in art.ground)
            {
                var tile = ScriptableObject.CreateInstance<Tile>();
                tile.hideFlags = HideFlags.DontSave;
                tile.sprite = sprite; tile.flags = TileFlags.None; tile.colliderType = Tile.ColliderType.None;
                tiles.Add(tile);
            }

            var width = Mathf.CeilToInt(worldArea.xMax - origin.x);
            var height = Mathf.CeilToInt(worldArea.yMax - origin.y);
            var cells = new TileBase[width * height];
            // 원본 그림은 좌상단 행 우선이고 Unity 셀은 좌하단 원점이므로 행을 뒤집는다. 조각을 섞지 않고 16×16 필드를 그대로 이어 붙인다.
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    cells[y * width + x] = tiles[(15 - y % 16) * 16 + x % 16];
            map.SetTilesBlock(new BoundsInt(0, 0, 0, width, height, 1), cells);
        }

        private void BuildProps(Rect playable, HunterRuinsArt art, HunterRuinsSorting sorting)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root.transform, false);
            var obstacleLayer = LayerMask.NameToLayer("Obstacle");
            foreach (var placement in HunterRuinsLayout.Build(playable.size))
            {
                var go = new GameObject(placement.Prop.ToString());
                go.transform.SetParent(props, false);
                go.transform.position = playable.center + placement.Position;
                go.transform.rotation = Quaternion.Euler(0f, 0f, placement.Rotation);
                var view = go.AddComponent<SpriteRenderer>();
                view.sprite = art.Get(placement.Prop); view.sharedMaterial = sorting.Material;
                view.sortingLayerID = sorting.LayerId; view.flipX = placement.Flip;
                view.spriteSortPoint = SpriteSortPoint.Pivot;
                switch (placement.Layer)
                {
                    case HunterRuinsLayer.Floor: view.sortingOrder = sorting.FloorOrder; break;
                    case HunterRuinsLayer.Low: view.sortingOrder = sorting.LowOrder; break;
                    default: view.sortingOrder = sorting.TallOrder; break;
                }

                PropCount++;
                if (!HunterRuinsLayout.TryGetCollider(placement.Prop, out var size)) continue;
                go.layer = obstacleLayer >= 0 ? obstacleLayer : 0;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = size; box.offset = new Vector2(0f, size.y * .5f); box.isTrigger = false;
                solids.Add(go); ColliderCount++;
            }
        }

        public void Destroy()
        {
            if (root != null) { root.SetActive(false); Dispose(root); root = null; }
            foreach (var tile in tiles) if (tile != null) Dispose(tile);
            tiles.Clear(); solids.Clear(); PropCount = ColliderCount = 0;
        }

        private static void Dispose(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
