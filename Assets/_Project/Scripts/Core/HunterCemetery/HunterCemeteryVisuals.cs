using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.HunterCemetery
{
    /// <summary>묘지 화면을 그릴 때 쓰는 기존 맵의 렌더 기준(재질·정렬 레이어·바닥 정렬 순서).</summary>
    public readonly struct HunterCemeterySorting
    {
        public readonly Material Material;
        public readonly int LayerId;
        public readonly int BaseOrder;

        public HunterCemeterySorting(Material material, int layerId, int baseOrder)
        {
            Material = material; LayerId = layerId; BaseOrder = baseOrder;
        }

        public int GroundOrder => BaseOrder + 2;
        public int FloorOrder => BaseOrder + 12;
        public int MistOrder => BaseOrder + 45;
        /// <summary>낮게 지나갈 수 있는 소품(숲 맵의 지나가는 소품과 같은 -50).</summary>
        public int LowOrder => BaseOrder + 50;
        /// <summary>막는 구조물은 캐릭터와 같은 순서(0)로 Y 정렬해 캐릭터가 앞뒤로 지나가게 한다.</summary>
        public int TallOrder => 0;
    }

    /// <summary>
    /// 공포 묘지 화면 한 벌: 연결 바닥 필드, 승인 시안 배치의 소품, 막는 구조물의 충돌체, 낮은 안개·영혼 입자.
    /// 전부 owner 아래 하나의 루트에 만들고 <see cref="Destroy"/> 한 번으로 모두 지운다(맵 전환·퇴장 때 남지 않는다).
    /// </summary>
    public sealed class HunterCemeteryVisuals
    {
        private GameObject root;
        private readonly List<Tile> tiles = new List<Tile>();
        private readonly List<GameObject> solids = new List<GameObject>();
        private int fxCount;

        public GameObject Root => root;
        public int PropCount { get; private set; }
        public int ColliderCount { get; private set; }
        public int FxCount => fxCount;
        public IReadOnlyList<GameObject> SolidObjects => solids;

        public HunterCemeteryVisuals(Transform owner, Rect worldArea, Rect playableArea, HunterCemeteryArt art, HunterCemeterySorting sorting)
        {
            root = new GameObject("HunterCemeteryVisuals", typeof(Grid));
            root.transform.SetParent(owner, false);
            BuildGround(worldArea, art, sorting);
            BuildProps(playableArea, art, sorting);
            BuildFx(playableArea, art, sorting);
        }

        private void BuildGround(Rect worldArea, HunterCemeteryArt art, HunterCemeterySorting sorting)
        {
            var go = new GameObject("CemeteryGround", typeof(Tilemap), typeof(TilemapRenderer));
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

        private void BuildProps(Rect playable, HunterCemeteryArt art, HunterCemeterySorting sorting)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root.transform, false);
            var obstacleLayer = LayerMask.NameToLayer("Obstacle");
            foreach (var placement in HunterCemeteryLayout.Build(playable.size))
            {
                var sprite = art.Get(placement.Prop);
                var go = new GameObject(placement.Prop.ToString());
                go.transform.SetParent(props, false);
                go.transform.position = playable.center + placement.Position;
                var view = go.AddComponent<SpriteRenderer>();
                view.sprite = sprite; view.sharedMaterial = sorting.Material;
                view.sortingLayerID = sorting.LayerId; view.flipX = placement.Flip;
                view.spriteSortPoint = SpriteSortPoint.Pivot;
                switch (placement.Layer)
                {
                    case HunterCemeteryLayer.Floor: view.sortingOrder = sorting.FloorOrder; break;
                    case HunterCemeteryLayer.Low: view.sortingOrder = sorting.LowOrder; break;
                    default: view.sortingOrder = sorting.TallOrder; break;
                }

                PropCount++;
                if (!HunterCemeteryLayout.TryGetCollider(placement.Prop, out var size)) continue;
                go.layer = obstacleLayer >= 0 ? obstacleLayer : 0;
                var box = go.AddComponent<BoxCollider2D>();
                box.size = size; box.offset = new Vector2(0f, size.y * .5f); box.isTrigger = false;
                solids.Add(go); ColliderCount++;
            }
        }

        private void BuildFx(Rect playable, HunterCemeteryArt art, HunterCemeterySorting sorting)
        {
            var fx = new GameObject("Fx").transform;
            fx.SetParent(root.transform, false);
            var scale = new Vector2(playable.width / HunterCemeteryLayout.ReferenceSize.x, playable.height / HunterCemeteryLayout.ReferenceSize.y);
            Spawn("Mist", HunterCemeteryLayout.MistSpots, art.mist, 2.5f, .45f, 0);
            Spawn("Mote", HunterCemeteryLayout.MoteSpots, art.motes, 4f, .8f, 1);

            void Spawn(string name, Vector2[] spots, Sprite[] frames, float fps, float drift, int seed)
            {
                for (var i = 0; i < spots.Length; i++)
                {
                    var go = new GameObject(name + "_" + i);
                    go.transform.SetParent(fx, false);
                    go.transform.position = playable.center + Vector2.Scale(spots[i], scale);
                    var view = go.AddComponent<SpriteRenderer>();
                    view.sprite = frames[(i + seed) % frames.Length]; view.sharedMaterial = sorting.Material;
                    view.sortingLayerID = sorting.LayerId; view.sortingOrder = sorting.MistOrder;
                    view.flipX = (i + seed) % 2 == 1;
                    var animator = go.AddComponent<HunterCemeteryFxAnimator>();
                    animator.Configure(view, frames, fps, drift, i * .37f + seed);
                    fxCount++;
                }
            }
        }

        public void Destroy()
        {
            if (root != null) { root.SetActive(false); Dispose(root); root = null; }
            foreach (var tile in tiles) if (tile != null) Dispose(tile);
            tiles.Clear(); solids.Clear(); PropCount = ColliderCount = fxCount = 0;
        }

        private static void Dispose(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }

    /// <summary>안개·영혼 입자의 프레임 순환과 아주 느린 좌우 흔들림. 시간은 Time.deltaTime이라 일시정지 중에는 멈춘다.</summary>
    public sealed class HunterCemeteryFxAnimator : MonoBehaviour
    {
        private SpriteRenderer view;
        private Sprite[] frames;
        private float fps = 2.5f, drift = .45f, phase;
        private float elapsed;
        private Vector3 origin;

        public void Configure(SpriteRenderer renderer, Sprite[] sprites, float framesPerSecond, float driftUnits, float phaseOffset)
        {
            view = renderer; frames = sprites; fps = Mathf.Max(.1f, framesPerSecond); drift = driftUnits; phase = phaseOffset;
            origin = transform.position;
        }

        private void Update()
        {
            if (view == null || frames == null || frames.Length == 0) return;
            elapsed += Time.deltaTime;
            view.sprite = frames[(int)((elapsed + phase) * fps) % frames.Length];
            transform.position = origin + new Vector3(Mathf.Sin((elapsed + phase) * .4f) * drift, 0f, 0f);
        }
    }
}
