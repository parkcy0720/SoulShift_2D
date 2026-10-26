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
