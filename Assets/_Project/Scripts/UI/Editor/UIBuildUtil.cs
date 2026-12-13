using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// 화면 생성 도구(HUD·Pause·이후 결과·선택 화면)가 함께 쓰는 UI 생성 함수.
    /// 생성기마다 같은 코드를 복사하지 않고, 고칠 때 한 곳만 바꾸려고 모았다.
    /// </summary>
    public static class UIBuildUtil
    {
        /// <summary>임시 기본 폰트. 한글 폰트는 별도 이슈에서 적용한다.</summary>
        public static Font LoadDefaultFont() => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // 한글 픽셀 폰트 Galmuri(OFL). 7은 크기 8, 9는 크기 10의 정수배에서만 선명하다(글자 높이 7px·9px).
        public const string SmallFontPath = "Assets/_Project/Art/UI/Fonts/Galmuri7.ttf";
        public const string NameFontPath = "Assets/_Project/Art/UI/Fonts/Galmuri9.ttf";
        public const int SmallFontSize = 8;
        public const int NameFontSize = 10;

        // 메뉴 버튼 글자. Galmuri11은 크기 12의 정수배에서 선명하다(글자 높이 11px).
        public const string MenuFontPath = "Assets/_Project/Art/UI/Fonts/Galmuri11.ttf";
        public const int MenuFontSize = 12;

        private static readonly Color TextShadowColor = new Color(0f, 0f, 0f, 0.85f);

        /// <summary>
        /// 픽셀 폰트를 계단 모양 그대로(안티에일리어싱 없이) 그리도록 Import 설정을 맞춘다.
        /// 기본 Smooth로 두면 8px 글자 가장자리가 번진다.
        /// </summary>
        public static Font LoadPixelFont(string path)
        {
            if (AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer
                && (importer.fontRenderingMode != FontRenderingMode.HintedRaster
                    || importer.fontTextureCase != FontTextureCase.Dynamic))
            {
                importer.fontRenderingMode = FontRenderingMode.HintedRaster;
                importer.fontTextureCase = FontTextureCase.Dynamic;
                importer.SaveAndReimport();
            }

            var loaded = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (loaded == null)
            {
                throw new InvalidDataException($"[UIBuild] 폰트를 찾지 못했습니다: {path}");
            }

            return loaded;
        }

        /// <summary>배경 위에서도 읽히도록 오른쪽 아래 1px 어두운 그림자만 붙인 텍스트(외곽선은 쓰지 않는다).</summary>
        public static Text CreateShadowText(string name, Transform parent, string value, Font font, int fontSize,
            TextAnchor alignment, Color color)
        {
            var text = CreateText(name, parent, value, font, fontSize, alignment, color);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = TextShadowColor;
            shadow.effectDistance = new Vector2(1f, -1f);
            return text;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>클릭을 받지 않는 텍스트. 클릭은 버튼 Image가 받는다.</summary>
        public static Text CreateText(string name, Transform parent, string value, Font font, int fontSize,
            TextAnchor alignment, Color color)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = fontSize;
            text.text = value;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>anchor 한 점 기준으로 배치한다. pivot도 같은 점에 둬서 offset이 화면 가장자리로부터의 거리가 된다.</summary>
        public static void Place(RectTransform rect, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        public static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        /// <summary>
        /// 화면 전체를 덮는 선택 화면(PAUSE·결과 등)의 뼈대. 반투명 배경이 클릭을 막고, 숨긴 상태로 만든다.
        /// HUD가 다른 Canvas에 있어도 위에 오도록 자체 정렬 순서를 갖는다.
        /// 정렬을 덮어쓴 Canvas는 자기 GraphicRaycaster가 있어야 버튼 클릭을 받는다.
        /// </summary>
        public static RectTransform CreateScreenPanel(string name, Transform canvas, Color dimColor, int sortingOrder)
        {
            var root = CreateRect(name, canvas);
            Stretch(root);

            var sorting = root.gameObject.AddComponent<Canvas>();
            sorting.overrideSorting = true;
            sorting.sortingOrder = sortingOrder;
            root.gameObject.AddComponent<GraphicRaycaster>();

            var background = root.gameObject.AddComponent<Image>();
            background.color = dimColor;
            root.gameObject.AddComponent<CanvasGroup>();

            // 숨긴 상태로 저장해, 컨트롤러가 없거나 연결이 빠진 Scene에서 화면을 덮지 않게 한다.
            root.gameObject.AddComponent<UIPanel>().SetVisible(false);
            return root;
        }

        /// <summary>화면 가운데 기준 세로 위치 y에 놓는 글자 버튼.</summary>
        public static Button CreateCenterButton(string name, Transform parent, string label, Font font, int fontSize,
            Vector2 size, Color color, float y)
        {
            var rect = CreateRect(name, parent);
            Place(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, y), size);

            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var text = CreateText("Label", rect, label, font, fontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }

        /// <summary>
        /// GameScreenController의 startPanel이 들어 있는 Canvas. 아무 Canvas나 고르면 HUD Canvas에 붙을 수 있다.
        /// </summary>
        public static Canvas FindScreenCanvas(SerializedObject controller)
        {
            var startPanel = controller.FindProperty("startPanel").objectReferenceValue as UIPanel;
            return startPanel != null ? startPanel.GetComponentInParent<Canvas>()?.rootCanvas : null;
        }

        /// <summary>이전에 만든 패널을 연결된 참조와 이름 두 경로로 찾아 지워 중복을 막는다.</summary>
        public static void RemoveOldPanel(SerializedObject controller, string panelField, Transform canvas, string panelName)
        {
            if (controller.FindProperty(panelField).objectReferenceValue is UIPanel linked)
            {
                Object.DestroyImmediate(linked.gameObject);
            }

            var named = canvas.Find(panelName);
            if (named != null)
            {
                Object.DestroyImmediate(named.gameObject);
            }
        }

        public static void SetSerialized(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogWarning($"[UIBuild] {target.GetType().Name}.{field} 필드를 찾지 못했습니다.");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
