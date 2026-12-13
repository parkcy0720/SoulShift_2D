using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SoulShift.UI.Story
{
    /// <summary>승인된 원본의 320×180 프레임과 이진 비트맵 글꼴을 하나의 Point 텍스처에 합성한다.</summary>
    public sealed class StoryPixelScreen : MonoBehaviour, IPointerClickHandler
    {
        [Serializable] public sealed class Line { public string speaker, text; }
        [Serializable] public sealed class Cut { public string id, label; public float duration; public Line[] lines; }
        [Serializable] private sealed class Glyph { public string character, bits; public int w, h, advance; }
        [Serializable] private sealed class Catalogue { public string[] palette; public Glyph[] glyphs; public Cut[] cuts; }
        private const int W = 320, H = 180;
        private readonly Dictionary<char, Glyph> font = new Dictionary<char, Glyph>();
        private readonly Color32[] pixels = new Color32[W * H];
        private readonly byte[] indices = new byte[W * H];
        private Color32[] palette;
        private Catalogue catalogue;
        private Texture2D texture;
        private RectTransform frame;
        private Image illustration;
        private Material illustrationMaterial;
        private Canvas canvas;
        private byte[] frames;
        private StoryPixelMotion motion;
        private int cutIndex = -1;
        private FirstPossessionCutsceneArt.BodyArt bodyArt;
        public Action Advance, Skip;
        // #699: 화면 오른쪽 위의 스킵 버튼(320x180 픽셀 좌표, 위가 y=0)과 대사창의 "다음" 삼각형(▶).
        public const int SkipX = 252, SkipY = 7, SkipW = 60, SkipH = 15;
        public const int TriangleX = 298, TriangleY = 137, TriangleRows = 9;
        public const byte TriangleColor = 13;
        public Cut Current => catalogue.cuts[cutIndex];
        public int CutCount => catalogue.cuts.Length;

        public void Initialize()
        {
            catalogue = JsonUtility.FromJson<Catalogue>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            palette = new Color32[catalogue.palette.Length];
            for (var i = 0; i < palette.Length; i++) { ColorUtility.TryParseHtmlString(catalogue.palette[i], out var c); palette[i] = c; }
            foreach (var g in catalogue.glyphs) font[g.character[0]] = g;
            canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32760;
            gameObject.AddComponent<GraphicRaycaster>();
            var backdrop = new GameObject("InputShield", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(transform, false);
            var full = (RectTransform)backdrop.transform; full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.sizeDelta = Vector2.zero;
            backdrop.GetComponent<Image>().color = Color.black;
            var picture = new GameObject("Native320", typeof(RectTransform), typeof(Image));
            picture.transform.SetParent(transform, false); frame = (RectTransform)picture.transform;
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            texture = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            illustration = picture.GetComponent<Image>(); illustration.raycastTarget = false; illustration.enabled = false;
            var overlay = new GameObject("DialoguePixels", typeof(RectTransform), typeof(RawImage));
            overlay.transform.SetParent(picture.transform, false);
            var overlayRect = (RectTransform)overlay.transform;
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one; overlayRect.sizeDelta = Vector2.zero;
            overlay.GetComponent<RawImage>().texture = texture;
            // Pointer events bubble from the RawImage to this single handler, including the pixel skip rectangle.
            gameObject.SetActive(false);
        }

        public void Show(int index) => Show(index, null, null);

        public void Show(int index, FirstPossessionCutsceneArt.BodyArt art)
        {
            var id = catalogue.cuts[index].id;
            Show(index, art?.IllustrationFor(id), id == "possession" ? art?.placeholder : null);
            bodyArt = art;
        }

        public string GetSpeaker(int lineIndex)
        {
            var speaker = bodyArt?.SpeakerFor(Current.id);
            return string.IsNullOrEmpty(speaker) ? Current.lines[lineIndex].speaker : speaker;
        }

        /// <summary>별도 Image로 그려 읽기 불가/아틀라스 Sprite도 지원한다. 누락 시 기존 프레임.</summary>
        public void Show(int index, Sprite sprite, TextAsset placeholder)
        {
            cutIndex = index; bodyArt = null;
            // 외부 호출에서도 최초 빙의 묶음 외의 그림은 교체하지 않는다.
            var isPossession = Current.id == "possession";
            var isBodyCut = isPossession || Current.id == "discovery" || Current.id == "interception";
            illustration.sprite = isBodyCut ? sprite : null;
            illustration.enabled = illustration.sprite != null;
            if (illustration.enabled)
            {
                if (illustrationMaterial == null)
                    illustrationMaterial = new Material(Resources.Load<Shader>("StoryIllustrationPixel"));
                illustrationMaterial.SetVector("_ArtUvRect", UnityEngine.Sprites.DataUtility.GetOuterUV(illustration.sprite));
                illustration.material = illustrationMaterial;
            }
            var packed = isPossession && placeholder != null ? placeholder : Resources.Load<TextAsset>("StoryCutscenes/" + Current.id);
            using (var input = new MemoryStream(packed.bytes))
            using (var gzip = new GZipStream(input, CompressionMode.Decompress))
            using (var output = new MemoryStream()) { gzip.CopyTo(output); frames = output.ToArray(); }
            if (frames.Length % (W * H) != 0) throw new InvalidDataException("Invalid story frame length");
            motion = frames.Length == W * H ? new StoryPixelMotion(Current.id, frames, palette) : null;
            gameObject.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        public void Draw(float time, int lineIndex, float reveal)
        {
            // All layout occurs in physical pixels: integer zoom and integer origin, with letterboxing.
            var scale = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(Screen.width / (float)W, Screen.height / (float)H)));
            frame.sizeDelta = new Vector2(W * scale, H * scale);
            frame.anchoredPosition = new Vector2(Screen.width % 2 == 0 ? 0 : -.5f, Screen.height % 2 == 0 ? 0 : -.5f);
            var seconds = time < Current.duration ? time : Current.duration + (time - Current.duration) % 2f;
            var count = frames.Length / (W * H);
            var at = Mathf.Clamp(Mathf.FloorToInt(seconds * 10), 0, count - 1) * W * H;
            Buffer.BlockCopy(frames, at, indices, 0, indices.Length);
            if (!illustration.enabled) motion?.Apply(indices, time);
            // Current.label은 편집용 메타데이터다. 장면 번호·영문 제목을 화면에 그리지 않는다.
            Panel(8, 131, 304, 47);
            var line = Current.lines[lineIndex];
            Text(GetSpeaker(lineIndex), 18, 136, 20, 210); Triangle();
            DrawSkipButton();
            Text(line.text.Substring(0, Mathf.Min(line.text.Length, Mathf.FloorToInt(reveal))), 18, 150, 13, 279, 2);
            for (var y = 0; y < H; y++) for (var x = 0; x < W; x++)
            {
                // 배경은 Sprite가 담당하고 대사창·스킵 버튼만 그 위에 합성한다.
                // 우상단 SKIP 버튼(#718, x252..312·y7..22)도 보존한다. #718 병합 후에는 SkipX·SkipY·SkipW·SkipH 상수로 바꿔도 된다.
                var isUi = (x >= 252 && x < 312 && y >= 7 && y < 22)
                    || (x >= 8 && x < 312 && y >= 131 && y < 178);
                pixels[(H - 1 - y) * W + x] = illustration.enabled && !isUi ? new Color32(0, 0, 0, 0) : palette[indices[y * W + x]];
            }
            texture.SetPixels32(pixels); texture.Apply(false, false);
        }

        // 대사가 나오는 동안 마우스 입력은 스킵 버튼 외에는 받지 않는다(실수 클릭으로 대사가 넘어가는 것을 막는다). 키보드 Enter·Space만 진행한다.
        // 이 화면이 마우스를 가로채는 InputShield라 뒤쪽 게임 화면 클릭도 막힌다. 버튼 밖 클릭은 여기서 버린다(#670 유지, #699).
        public void OnPointerClick(PointerEventData e)
        {
            if (e == null || e.button != PointerEventData.InputButton.Left || frame == null) return;
            if (IsSkipButtonAt(e.position)) Skip?.Invoke();
        }

        /// <summary>화면 좌표(픽셀)가 스킵 버튼 위인지. 320x180 프레임 안의 위치로 환산해 비교한다.</summary>
        public bool IsSkipButtonAt(Vector2 screenPosition)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(frame, screenPosition, null, out var local)) return false;
            var rect = frame.rect;
            if (rect.width <= 0f || rect.height <= 0f) return false;
            var x = (local.x - rect.xMin) / rect.width * W;
            var y = (rect.yMax - local.y) / rect.height * H;
            return x >= SkipX && x < SkipX + SkipW && y >= SkipY && y < SkipY + SkipH;
        }

        private void Triangle()
        {
            for (var r = 0; r < TriangleRows; r++) Rect(TriangleX, TriangleY + r, 5 - Mathf.Abs(r - TriangleRows / 2), 1, TriangleColor);
        }

        private void DrawSkipButton()
        {
            Panel(SkipX, SkipY, SkipW, SkipH);
            Text("SKIP", SkipX + 7, SkipY + 2, 13, 26); Text("ESC", SkipX + 33, SkipY + 2, 10, 24);
        }

        private void Dot(int x, int y, byte c) { if (x >= 0 && x < W && y >= 0 && y < H) indices[y * W + x] = c; }
        private void Rect(int x, int y, int w, int h, byte c) { for (var yy = y; yy < y + h; yy++) for (var xx = x; xx < x + w; xx++) Dot(xx, yy, c); }
        private void Text(string value, int x, int y, byte color, int width, int rows = 1)
        {
            var xx = x; var row = 1;
            foreach (var ch in value)
            {
                if (!font.TryGetValue(ch, out var g)) g = font['?'];
                if (xx + g.advance > x + width) { xx = x; y += 12; if (++row > rows) return; }
                for (var gy = 0; gy < g.h; gy++) for (var gx = 0; gx < g.w; gx++) if (g.bits[gy * g.w + gx] == '1') Dot(xx + gx, y + gy, color);
                xx += g.advance;
            }
        }
        private void Panel(int x, int y, int w, int h)
        {
            // 글자의 빈 픽셀 사이로 배경 무늬가 비치지 않도록 단색을 쓴다.
            Rect(x + 2, y + 2, w - 4, h - 4, 1);
            Rect(x + 3, y, w - 6, 1, 8); Rect(x + 3, y + 1, w - 6, 1, 4);
            Rect(x + 3, y + h - 1, w - 6, 1, 8); Rect(x + 3, y + h - 2, w - 6, 1, 4);
            Rect(x, y + 3, 1, h - 6, 8); Rect(x + 1, y + 3, 1, h - 6, 4);
            Rect(x + w - 1, y + 3, 1, h - 6, 8); Rect(x + w - 2, y + 3, 1, h - 6, 4);
            foreach (var corner in new[] {new Vector4(x,y,1,1), new Vector4(x+w-1,y,-1,1), new Vector4(x,y+h-1,1,-1),new Vector4(x+w-1,y+h-1,-1,-1)})
            {
                var cx=(int)corner.x; var cy=(int)corner.y; var dx=(int)corner.z; var dy=(int)corner.w;
                Dot(cx+2*dx,cy,10); Dot(cx+dx,cy+dy,10); Dot(cx,cy+2*dy,10); Dot(cx+2*dx,cy+2*dy,5);
            }
        }
        private void OnDestroy() { if (texture != null) Destroy(texture); if (illustrationMaterial != null) Destroy(illustrationMaterial); }
    }
}
