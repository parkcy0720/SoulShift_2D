using System;
using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.HunterMapChange
{
    /// <summary>맵을 끄기 전에 화면만 넘겨받아 확산 동안 계속 보여 줄 수 있는 어댑터.</summary>
    public interface IHunterMapRevealable
    {
        /// <summary>이 어댑터가 만드는 타일맵·스프라이트만 들어가는 부모. 화면이 없으면 null.</summary>
        Transform RevealRoot { get; }

        /// <summary>
        /// 지금 화면의 소유권을 넘긴다. 이후 <see cref="IHunterMapHandle.Deactivate"/>는 이 화면을 지우지 않으며,
        /// 받은 쪽이 <see cref="HunterMapGhost.Dispose"/>를 불러 지운다. 화면이 없으면 null.
        /// </summary>
        HunterMapGhost DetachVisuals();
    }

    /// <summary>넘겨받은 옛 맵 화면. Dispose는 루트와 실행 중에 만든 타일·그림을 모두 지운다.</summary>
    public sealed class HunterMapGhost
    {
        public GameObject Root { get; }
        public Action Dispose { get; }
        public HunterMapGhost(GameObject root, Action dispose) { Root = root; Dispose = dispose; }
    }

    /// <summary>
    /// #552 맵 확산 연출 한 번. 보스 발밑에서 경계가 퍼지며 바닥이 2×2칸 석판 단위로 옛 맵 면에서 접혔다가 새 맵 면으로
    /// 펼쳐지고(석판마다 빛 윤곽선), 소품은 경계가 지날 때 옛 것은 가라앉고 새 것은 솟아오른다. 경계에는 보스 등장 필드 확장의 빛 테두리·그림자 띠·불티를 그대로 쓴다.
    /// 시간은 <see cref="Sample"/>에 준 진행도로만 흐르므로 정지하면 그 모습에서 멈춘다. 판정·충돌·맵 효과는 바꾸지 않는다.
    /// 보스 등장·처치 때는 자체 경계를 만들지 않고 <see cref="Follow"/>로 보스 필드 확장의 경계를 따라 뒤집는다.
    /// </summary>
    internal sealed class HunterMapSpread
    {
        // 뒤집히는 칸이 보이는 띠의 폭과, 칸마다 조금씩 어긋나게 뒤집히는 최대 시차(유닛).
        private const float Band = 3f;
        private const float Stagger = 1.2f;
        // 함께 뒤집히는 석판 한 변(칸)과 윤곽선 그림의 픽셀 밀도.
        private const int Slab = 2;
        private const int PixelsPerUnit = 32;
        private const float StartRadius = 1.2f;
        private const float FallbackViewRadius = 14f;
        private const int ShadowLayers = 3;
        private const int EmberCount = 96;
        // 바닥 타일맵 정렬 순서에 더하는 값. 맵 바닥·낮은 소품(최대 +60 미만) 위, 캐릭터(0) 아래다.
        private const int VoidOrder = 1;
        private const int ShadowOrder = 60;
        private const int GlintOrder = 61;
        private const int RimOrder = 62;
        private const int EmberOrder = 63;
        private static readonly Color VoidColor = new Color(0.07f, 0.02f, 0.12f, 1f);
        private static readonly Matrix4x4 Hidden = Matrix4x4.Scale(new Vector3(0f, 0f, 1f));

        private sealed class Face
        {
            public Tilemap Map;
            public Vector3Int Cell;
            public SpriteRenderer Sprite;
            public Vector3 Scale;
            public Color Color;
            public Vector2 Pivot, World, Anchor;
            public Vector2Int Slab;
            public float Distance;
            public bool IsNew, Horizontal, Started, Solid;
            public TileFlags Locks;
        }

        // 뒤집히는 석판 하나의 빛 윤곽선. 옛 면과 새 면이 같이 쓴다.
        private struct Glint { public Vector2 Center; public float Distance; public bool Horizontal; }

        private readonly BossFieldFrontStyle style;
        private readonly int seed;
        private readonly int layerId, baseOrder;
        private readonly GameObject root, ghostRoot;
        private readonly List<Face> faces = new List<Face>();
        private readonly List<Face> active = new List<Face>();
        private readonly List<Action> ghostDisposals = new List<Action>();
        private readonly Dictionary<Vector2Int, Glint> slabs = new Dictionary<Vector2Int, Glint>();
        private readonly List<Glint> glints = new List<Glint>();
        private readonly List<SpriteRenderer> glintViews = new List<SpriteRenderer>();
        private Texture2D glintTexture;
        private Sprite glintSprite;
        private Material glintMaterial;
        private int nextGlint;
        private LineRenderer rim, echo;
        private LineRenderer[] shadows = Array.Empty<LineRenderer>();
        private BossFieldOverlay gap;
        private BossFieldSparkles embers;
        private Material runtimeMaterial;
        private Func<float, float> edge;
        private Func<float, Vector2> emberPoint;
        private float viewRadius, farRadius, lastProgress;
        private int next;
        private bool finished, arranged;

        public Vector2 Origin { get; private set; }
        public float FrontRadius { get; private set; } = StartRadius;

        public HunterMapSpread(Transform owner, TilemapRenderer reference, BossFieldFrontStyle frontStyle, Vector2 origin, int edgeSeed)
        {
            style = frontStyle; Origin = origin; seed = edgeSeed;
            layerId = reference != null ? reference.sortingLayerID : 0;
            baseOrder = reference != null ? reference.sortingOrder : -100;
            root = new GameObject("HunterMapSpread");
            root.transform.SetParent(owner, false);
            ghostRoot = new GameObject("HunterMapGhost");
            ghostRoot.transform.SetParent(root.transform, false);
        }

        /// <summary>옛 맵을 끄기 직전에 부른다. 화면을 넘겨받고, 함께 사라질 효과 그림(발판 등)은 복사해 둔다.</summary>
        public void CaptureOld(IHunterMapHandle handle)
        {
            if (!(handle is IHunterMapRevealable old)) return;
            // 화면을 넘기면 RevealRoot가 비는 어댑터가 있으므로 먼저 잡아 둔다.
            var revealRoot = old.RevealRoot;
            if (revealRoot == null) return;
            var detached = old.DetachVisuals();
            // 넘겨받은 화면을 떼어 낸 뒤 남은 것은 효과가 소유한 그림이라 Deactivate에서 지워진다. 모습만 복사한다.
            foreach (var sprite in revealRoot.GetComponentsInChildren<SpriteRenderer>())
                if ((detached == null || !sprite.transform.IsChildOf(detached.Root.transform)) && !sprite.transform.IsChildOf(root.transform) &&
                    sprite.enabled && !sprite.forceRenderingOff && sprite.sprite != null)
                    Copy(sprite);
            if (detached == null || detached.Root == null) return;
            detached.Root.name = "OldMapVisuals";
            detached.Root.transform.SetParent(ghostRoot.transform, true);
            // 옛 맵의 길막은 즉시 사라진다. 보이는 모습만 남긴다.
            foreach (var collider in detached.Root.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            ghostDisposals.Add(detached.Dispose);
        }

        /// <summary>새 맵을 켠 직후 부른다. 새 맵을 경계 밖에서는 보이지 않게 가리고 자체 경계 연출을 시작한다.</summary>
        public void RevealNew(IHunterMapHandle handle)
        {
            Prepare(handle);
            Arrange(OwnDistance);
            viewRadius = CameraRadius();
            farRadius = (faces.Count > 0 ? faces[faces.Count - 1].Distance : viewRadius) + Band + 1f;
            BuildFront();
            Sample(0f);
        }

        /// <summary>
        /// 보스 필드 확장의 경계를 따라갈 준비를 한다. 등장이면 새 맵을 모두 가리고, 처치(handle 없음)면 넘겨받은 옛 화면만 남긴다.
        /// </summary>
        public void Prepare(IHunterMapHandle handle)
        {
            Collect(ghostRoot.transform, false);
            if (handle is IHunterMapRevealable revealable && revealable.RevealRoot != null) Collect(revealable.RevealRoot, true);
            foreach (var face in faces)
            {
                if (!face.IsNew) continue;
                if (face.Map != null) face.Map.SetTransformMatrix(face.Cell, Hidden);
                else face.Sprite.forceRenderingOff = true;
            }
        }

        /// <summary>
        /// 보스 필드 확장(themeIndex)이 진행되는 동안 그 경계가 지난 자리를 뒤집는다. 테두리·불티는 필드 확장이 그린다.
        /// 확장이 끝났거나 다른 전환으로 바뀌었으면 false(호출한 쪽이 <see cref="Finish"/>한다).
        /// </summary>
        public bool Follow(BossMapThemeController theme, int themeIndex)
        {
            if (finished || theme == null || !theme.isActiveAndEnabled || !theme.IsTransitioning || theme.ActiveThemeIndex != themeIndex) return false;
            if (!arranged)
            {
                // 필드 확장의 중심과 모양은 그쪽이 보스 알림을 받은 뒤에야 정해진다.
                Origin = theme.FrontOrigin;
                Arrange(world => theme.FrontDistance(world));
                var plain = style.ShadowMaterial != null ? style.ShadowMaterial : PlainMaterial();
                if (plain != null) BuildGlint(plain);
            }

            var radius = theme.FrontRadius;
            if (radius < 0f) return true;
            FrontRadius = radius;
            Advance();
            DrawGlints(0f);
            return true;
        }

        /// <summary>확산 진행도(0~1)의 모습을 그린다. 진행도는 줄어들지 않는다.</summary>
        public void Sample(float progress)
        {
            if (finished) return;
            progress = Mathf.Max(lastProgress, Mathf.Clamp01(progress));
            var seconds = (progress - lastProgress) * HunterMapChangeRules.SpreadSeconds;
            lastProgress = progress;
            FrontRadius = HunterMapSpreadRules.FrontRadius(progress, StartRadius, viewRadius, farRadius);
            Advance();
            DrawFront(progress);
            DrawGlints(progress);
            TickEmbers(seconds);
        }

        /// <summary>연출을 끝낸다: 새 맵을 온전한 상태로 되돌리고 옛 맵 화면과 경계 효과를 지운다. 여러 번 불려도 안전하다.</summary>
        public void Finish()
        {
            if (finished) return;
            finished = true;
            foreach (var face in faces) if (face.IsNew) Settle(face);
            faces.Clear(); active.Clear(); slabs.Clear(); glints.Clear(); glintViews.Clear();
            if (glintSprite != null) DestroyOwned(glintSprite);
            if (glintTexture != null) DestroyOwned(glintTexture);
            embers?.Destroy(); embers = null;
            gap?.Destroy(); gap = null;
            if (root != null) root.SetActive(false);
            foreach (var dispose in ghostDisposals) dispose?.Invoke();
            ghostDisposals.Clear();
            if (root != null) DestroyOwned(root);
            if (runtimeMaterial != null) DestroyOwned(runtimeMaterial);
        }

        private void Advance()
        {
            while (next < faces.Count && faces[next].Distance < FrontRadius) active.Add(faces[next++]);
            for (var i = active.Count - 1; i >= 0; i--)
                if (Flip(active[i])) active.RemoveAt(i);
        }

        // 칸·석판의 경계까지 거리를 정하고 뒤집히는 순서로 정렬한다.
        private void Arrange(Func<Vector2, float> distance)
        {
            arranged = true;
            foreach (var key in new List<Vector2Int>(slabs.Keys))
            {
                var slab = slabs[key];
                slab.Distance = distance(slab.Center) + Delay(slab.Center);
                slab.Horizontal = IsHorizontal(slab.Center);
                slabs[key] = slab;
            }
            foreach (var face in faces)
            {
                if (face.Map == null) { face.Distance = distance(face.World) + Delay(face.World); continue; }
                var slab = slabs[face.Slab];
                face.Distance = slab.Distance; face.Horizontal = slab.Horizontal;
            }
            faces.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            glints.AddRange(slabs.Values);
            glints.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        private void Copy(SpriteRenderer source)
        {
            var go = new GameObject("OldMapSprite");
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            go.transform.SetParent(ghostRoot.transform, true);
            var copy = go.AddComponent<SpriteRenderer>();
            copy.sprite = source.sprite; copy.sharedMaterial = source.sharedMaterial; copy.color = source.color;
            copy.sortingLayerID = source.sortingLayerID; copy.sortingOrder = source.sortingOrder;
            copy.spriteSortPoint = source.spriteSortPoint; copy.flipX = source.flipX; copy.flipY = source.flipY;
        }

        private void Collect(Transform parent, bool isNew)
        {
            foreach (var map in parent.GetComponentsInChildren<Tilemap>())
            {
                // 옛 화면은 root 아래에 있으므로, 새 맵을 모을 때 다시 담지 않는다.
                if (isNew && map.transform.IsChildOf(root.transform)) continue;
                foreach (var cell in map.cellBounds.allPositionsWithin)
                {
                    if (!map.HasTile(cell)) continue;
                    // 잠긴 칸만 풀고, 연출이 끝나면 되돌린다.
                    var flags = map.GetTileFlags(cell);
                    var locks = flags & (TileFlags.LockColor | TileFlags.LockTransform);
                    if (locks != TileFlags.None) map.SetTileFlags(cell, flags & ~locks);
                    var world = (Vector2)map.GetCellCenterWorld(cell);
                    var key = new Vector2Int(Mathf.FloorToInt(world.x / Slab), Mathf.FloorToInt(world.y / Slab));
                    var center = new Vector2(key.x + 0.5f, key.y + 0.5f) * Slab;
                    if (!slabs.ContainsKey(key)) slabs.Add(key, new Glint { Center = center });
                    faces.Add(new Face { Map = map, Cell = cell, IsNew = isNew, Slab = key, World = world, Pivot = center - world, Locks = locks });
                }
            }
            foreach (var sprite in parent.GetComponentsInChildren<SpriteRenderer>())
            {
                if (isNew && sprite.transform.IsChildOf(root.transform)) continue;
                if (sprite.forceRenderingOff) continue;
                var world = (Vector2)sprite.transform.position;
                // 충돌체가 있는 소품은 크기를 바꾸면 길막도 함께 변하므로 보이기·숨기기만 한다.
                var solid = isNew && sprite.GetComponentInChildren<Collider2D>(true) != null;
                faces.Add(new Face { Sprite = sprite, Scale = sprite.transform.localScale, IsNew = isNew, World = world, Solid = solid });
            }
        }

        // 자체 경계의 거리: 보스 등장 필드와 같은 들쭉날쭉함.
        private float OwnDistance(Vector2 world)
        {
            var delta = world - Origin;
            var length = delta.magnitude;
            var amplitude = BossMapThemePolicy.JaggednessAt(length, style.Jaggedness, style.JaggedFullRadius);
            return length - BossMapThemePolicy.EdgeOffset(Mathf.Atan2(delta.y, delta.x), seed, amplitude);
        }

        // 석판마다의 시차. 같은 위치의 옛 면·새 면은 같은 값을 쓴다.
        private float Delay(Vector2 world)
        {
            var hash = unchecked((uint)(Mathf.FloorToInt(world.x) * 73856093 ^ Mathf.FloorToInt(world.y) * 19349663 ^ seed));
            return (hash % 1000u) / 1000f * Stagger;
        }

        // 경계가 지나가는 방향을 축으로 뒤집는다(옆에서 오면 좌우로, 위아래에서 오면 상하로).
        private bool IsHorizontal(Vector2 world) => Mathf.Abs(world.x - Origin.x) >= Mathf.Abs(world.y - Origin.y);

        // 뒤집기가 끝났으면 true.
        private bool Flip(Face face)
        {
            var flip = HunterMapSpreadRules.FlipProgress(face.Distance, FrontRadius, Band);
            if (flip >= 1f)
            {
                if (face.IsNew) Settle(face);
                else if (face.Map != null) face.Map.SetTransformMatrix(face.Cell, Hidden);
                else if (face.Sprite != null) face.Sprite.forceRenderingOff = true;
                return true;
            }

            var width = face.IsNew ? HunterMapSpreadRules.NewFace(flip) : HunterMapSpreadRules.OldFace(flip);
            if (face.Map != null)
            {
                if (!face.Started) { face.Started = true; face.Color = face.Map.GetColor(face.Cell); }
                var glow = Mathf.Sin(flip * Mathf.PI);
                var scale = SlabScale(width, glow, face.Horizontal);
                // 석판 중심을 축으로 접는다: 각 칸은 크기가 줄며 석판 중심 쪽으로 모인다. 폭이 0인 면은 완전히 숨긴다.
                var offset = new Vector3(face.Pivot.x * (1f - scale.x), face.Pivot.y * (1f - scale.y) + Lift * glow, 0f);
                face.Map.SetTransformMatrix(face.Cell, width <= 0f ? Hidden : Matrix4x4.TRS(offset, Quaternion.identity, scale));
                var tint = Color.Lerp(style.GlowColor, Color.white, 0.2f);
                tint.a = 1f;
                face.Map.SetColor(face.Cell, face.Color * Color.Lerp(Color.white, tint, glow));
            }
            else if (face.Sprite != null)
            {
                face.Sprite.forceRenderingOff = width <= 0f;
                if (face.Solid) return false;
                // 옛 소품은 바닥으로 가라앉고, 새 소품은 살짝 튀어 오르며 선다.
                var rise = face.IsNew ? width + 0.25f * Mathf.Sin(width * Mathf.PI) : width;
                var spread = Mathf.Lerp(0.6f, 1f, width);
                face.Sprite.transform.localScale = Vector3.Scale(face.Scale, new Vector3(spread, rise, 1f));
            }

            return false;
        }

        private const float Lift = 0.35f;

        // 접히는 축은 width, 다른 축은 살짝 줄여 이웃 석판과 틈이 보이게 한다.
        private static Vector3 SlabScale(float width, float glow, bool horizontal)
        {
            var side = 1f - 0.08f * glow;
            return horizontal ? new Vector3(width, side, 1f) : new Vector3(side, width, 1f);
        }

        private void DrawGlints(float progress)
        {
            if (glintSprite == null) return;
            // 이미 다 지나간 석판은 건너뛴다.
            while (nextGlint < glints.Count && HunterMapSpreadRules.FlipProgress(glints[nextGlint].Distance, FrontRadius, Band) >= 1f) nextGlint++;
            var camera = Camera.main;
            var view = camera != null && camera.orthographic
                ? new Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize) + Vector2.one * Slab
                : Vector2.positiveInfinity;
            var center = camera != null ? (Vector2)camera.transform.position : Origin;
            var used = 0;
            var bright = Color.Lerp(style.GlowColor, Color.white, 0.45f);
            for (var i = nextGlint; i < glints.Count && glints[i].Distance < FrontRadius && progress < 1f; i++)
            {
                var slab = glints[i];
                if (Mathf.Abs(slab.Center.x - center.x) > view.x || Mathf.Abs(slab.Center.y - center.y) > view.y) continue;
                var flip = HunterMapSpreadRules.FlipProgress(slab.Distance, FrontRadius, Band);
                var glow = Mathf.Sin(flip * Mathf.PI);
                var width = Mathf.Max(HunterMapSpreadRules.OldFace(flip), HunterMapSpreadRules.NewFace(flip));
                if (used == glintViews.Count) glintViews.Add(CreateGlint());
                var renderer = glintViews[used++];
                renderer.enabled = true;
                // 옆면이 보이는 순간에도 가는 빛줄기가 남도록 최소 폭을 둔다.
                renderer.transform.position = slab.Center + new Vector2(0f, Lift * glow);
                renderer.transform.localScale = SlabScale(Mathf.Max(0.08f, width), glow, slab.Horizontal);
                bright.a = glow;
                renderer.color = bright;
            }
            for (var i = used; i < glintViews.Count; i++) glintViews[i].enabled = false;
        }

        private SpriteRenderer CreateGlint()
        {
            var go = new GameObject("SlabGlint");
            go.transform.SetParent(root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = glintSprite; renderer.sharedMaterial = glintMaterial;
            renderer.sortingLayerID = layerId; renderer.sortingOrder = baseOrder + GlintOrder;
            return renderer;
        }

        // 석판 크기의 픽셀 윤곽선: 밝은 바깥 테두리, 옅은 안쪽 테두리, 희미한 면.
        private void BuildGlint(Material material)
        {
            var size = Slab * PixelsPerUnit;
            glintTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var inset = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                    var alpha = inset < 1 ? (byte)0 : inset < 3 ? (byte)255 : inset < 6 ? (byte)110 : (byte)38;
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            glintTexture.SetPixels32(pixels);
            glintTexture.Apply();
            glintSprite = Sprite.Create(glintTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
            glintSprite.hideFlags = HideFlags.DontSave;
            glintMaterial = material;
        }

        private static void Settle(Face face)
        {
            if (face.Map != null)
            {
                face.Map.SetTransformMatrix(face.Cell, Matrix4x4.identity);
                if (face.Started) { face.Map.SetColor(face.Cell, face.Color); face.Started = false; }
                if (face.Locks != TileFlags.None) face.Map.SetTileFlags(face.Cell, face.Map.GetTileFlags(face.Cell) | face.Locks);
            }
            else if (face.Sprite != null)
            {
                face.Sprite.forceRenderingOff = false;
                if (!face.Solid) face.Sprite.transform.localScale = face.Scale;
            }
        }

        private float CameraRadius()
        {
            var camera = Camera.main;
            if (camera == null || !camera.orthographic) return FallbackViewRadius;
            var half = new Vector2(camera.orthographicSize * camera.aspect, camera.orthographicSize);
            var offset = (Vector2)camera.transform.position - Origin;
            return new Vector2(Mathf.Abs(offset.x) + half.x, Mathf.Abs(offset.y) + half.y).magnitude + 1f;
        }

        private void BuildFront()
        {
            edge = angle => BossMapThemePolicy.EdgeOffset(angle, seed,
                BossMapThemePolicy.JaggednessAt(FrontRadius, style.Jaggedness, style.JaggedFullRadius));
            var glowMaterial = style.RimMaterial != null ? style.RimMaterial : PlainMaterial();
            var plain = style.ShadowMaterial != null ? style.ShadowMaterial : PlainMaterial();
            if (glowMaterial == null || plain == null) return;
            // 접히는 칸 사이로 원래 숲이 비치지 않게 띠 아래를 어둡게 깐다.
            gap = new BossFieldOverlay(root.transform, plain, layerId, baseOrder + VoidOrder);
            shadows = new LineRenderer[ShadowLayers];
            for (var i = 0; i < ShadowLayers; i++) shadows[i] = Line("Shadow" + i, plain, ShadowOrder);
            rim = Line("Rim", glowMaterial, RimOrder);
            echo = Line("EchoRim", glowMaterial, RimOrder);
            var texture = glowMaterial.mainTexture;
            if (texture != null && texture.width > 0)
                foreach (var line in new[] { rim, echo })
                {
                    line.textureMode = LineTextureMode.Tile;
                    line.textureScale = new Vector2(texture.height / (float)texture.width, 1f);
                }
            BuildGlint(plain);
            embers = new BossFieldSparkles(root.transform, EmberCount, style.SparkleFrames, plain, layerId, baseOrder + EmberOrder);
            emberPoint = angle => Point(angle, FrontRadius - 0.17f);
        }

        private LineRenderer Line(string name, Material material, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true; line.loop = true;
            line.numCornerVertices = 0; line.numCapVertices = 0;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.sortingLayerID = layerId; line.sortingOrder = baseOrder + order;
            line.positionCount = style.Segments;
            return line;
        }

        private Vector2 Point(float angle, float radius) =>
            Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Max(0f, radius + edge(angle));

        private void DrawFront(float progress)
        {
            if (rim == null) return;
            var opacity = 1f - Mathf.InverseLerp(0.85f, 1f, progress);
            // 시차와 석판 크기 때문에 늦게 뒤집히는 칸 아래까지 깔리도록 안쪽을 넉넉히 덮는다.
            gap.Draw(Origin, Mathf.Max(0f, FrontRadius - Band - Stagger - Slab - style.Jaggedness), edge, style.Segments, Color.clear,
                progress < 1f ? VoidColor : Color.clear, FrontRadius + style.Jaggedness + 0.3f);

            var glow = style.GlowColor;
            glow.a *= opacity;
            rim.startColor = rim.endColor = glow;
            rim.startWidth = rim.endWidth = style.RimWidth;
            // 뒤따르는 옅은 두 번째 윤곽선: 접힘이 끝나는 자리를 따라간다.
            glow.a *= 0.45f;
            echo.startColor = echo.endColor = glow;
            echo.startWidth = echo.endWidth = style.RimWidth * 0.5f;
            echo.enabled = FrontRadius > Band;
            // 그림자 띠는 뒤집히는 칸이 보이도록 등장 연출보다 좁고 옅게 쓴다.
            var layerWidth = style.ShadowWidth * 0.6f / ShadowLayers;
            for (var k = 0; k < ShadowLayers; k++)
            {
                var color = style.ShadowColor;
                color.a *= 0.6f * opacity * (1f - k / (float)ShadowLayers);
                shadows[k].startColor = shadows[k].endColor = color;
                shadows[k].startWidth = shadows[k].endWidth = layerWidth;
                shadows[k].enabled = layerWidth > 0f;
            }

            for (var i = 0; i < style.Segments; i++)
            {
                var angle = i * Mathf.PI * 2f / style.Segments;
                rim.SetPosition(i, Point(angle, FrontRadius));
                echo.SetPosition(i, Point(angle, FrontRadius - Band * 0.9f));
                for (var k = 0; k < ShadowLayers; k++) shadows[k].SetPosition(i, Point(angle, FrontRadius - layerWidth * (k + 0.5f)));
            }
        }

        private void TickEmbers(float seconds)
        {
            var camera = Camera.main;
            if (embers == null || camera == null || !camera.orthographic || !(seconds > 0f)) return;
            var height = camera.orthographicSize * 2f;
            var width = height * camera.aspect;
            var center = (Vector2)camera.transform.position;
            embers.Tick(seconds, new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height),
                _ => true, Color.Lerp(style.GlowColor, Color.white, 0.25f), 0.34f, 1.4f, emberPoint);
        }

        private Material PlainMaterial()
        {
            if (runtimeMaterial != null) return runtimeMaterial;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;
            runtimeMaterial = new Material(shader) { name = "HunterMapSpread (Runtime)", hideFlags = HideFlags.DontSave };
            return runtimeMaterial;
        }

        private static void DestroyOwned(Object value)
        {
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
