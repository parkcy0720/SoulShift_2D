using SoulShift.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Skills.Automatic
{
    internal static class MageEffectUtility
    {
        internal static bool Inside(Rect area, Vector2 p) => p.x >= area.xMin && p.x <= area.xMax
            && p.y >= area.yMin && p.y <= area.yMax;
        internal static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        internal static bool Count(float value) => Positive(value) && value <= 64f && value == Mathf.Floor(value);
        // sortingOrder: 캐릭터(0)보다 낮으면 몸 뒤(바닥)에, 높으면 몸 위에 그려진다. 기본 10은 몸 위.
        internal static GameObject Visual(string name, Sprite sprite, Vector2 p, float diameter, Color color, Transform owner, int sortingOrder = 10)
        {
            if (sprite == null) return null;
            var obj = new GameObject(name);
            if (owner.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            obj.transform.position = new Vector3(p.x, p.y, owner.position.z);
            var renderer = obj.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = sortingOrder;
            var size = sprite.bounds.size;
            obj.transform.localScale = new Vector3(size.x > 0f ? diameter / size.x : 1f,
                size.y > 0f ? diameter / size.y : 1f, 1f);
            return obj;
        }
        internal static void RemoveVisual(GameObject obj)
        {
            if (obj == null) return;
            obj.SetActive(false);
            if (Application.isPlaying) Object.Destroy(obj); else Object.DestroyImmediate(obj);
        }
    }
}
