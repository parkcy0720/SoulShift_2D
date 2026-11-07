using System;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 보스 필드 안에서 작은 빛 알갱이가 반짝였다 사라진다(연출 시안의 보라 점). 카메라 화면 안에서만 만들어 수를 고정한다.
    /// 필드인지 여부는 컨트롤러가 알려 주고, 이 클래스는 위치·수명·프레임만 다룬다. 충돌·피해는 없다.
    /// </summary>
    internal sealed class BossFieldSparkles
    {
        private sealed class Spark
        {
            public SpriteRenderer Renderer;
            public Vector2 Position;
            public float Age, Life;
            public bool Visible;
        }

        private readonly Spark[] sparks;
        private readonly Sprite[] frames;
        private readonly GameObject root;
        private readonly System.Random random = new System.Random(279);
        private bool wasEmittingAtEdge;

        public BossFieldSparkles(Transform parent, int count, Sprite[] frames, Material material, int sortingLayerId, int sortingOrder)
        {
            this.frames = frames ?? Array.Empty<Sprite>();
            root = new GameObject("BossFieldSparkles") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(parent, false);
            sparks = new Spark[this.frames.Length == 0 ? 0 : Mathf.Max(0, count)];
            for (var i = 0; i < sparks.Length; i++)
            {
                var obj = new GameObject("Spark_" + i) { hideFlags = HideFlags.DontSave };
                obj.transform.SetParent(root.transform, false);
                var renderer = obj.AddComponent<SpriteRenderer>();
                if (material != null) renderer.sharedMaterial = material;
                renderer.sortingLayerID = sortingLayerId;
                renderer.sortingOrder = sortingOrder;
                renderer.enabled = false;
                // 처음엔 수명을 흩어 놓아 한꺼번에 나타나지 않게 한다.
                sparks[i] = new Spark { Renderer = renderer, Life = 0.1f + (float)random.NextDouble(), Age = 0f };
            }
        }

        public void Tick(float deltaTime, Rect view, Func<Vector2, bool> insideField, Color color, float lifetime,
            float drift, Func<float, Vector2> edgePoint = null)
        {
            var emittingAtEdge = edgePoint != null;
            var modeChanged = emittingAtEdge != wasEmittingAtEdge;
            wasEmittingAtEdge = emittingAtEdge;
            foreach (var spark in sparks)
            {
                if (modeChanged)
                {
                    spark.Visible = false;
                    spark.Age = emittingAtEdge ? spark.Life : 0f;
                    spark.Renderer.transform.localScale = Vector3.one;
                }
                spark.Age += deltaTime;
                if (spark.Age >= spark.Life)
                {
                    // 다시 태어날 자리를 화면 안에서 고르고, 필드 밖이면 이번에는 숨겨 둔다.
                    spark.Age = 0f;
                    spark.Life = lifetime * (0.6f + 0.8f * (float)random.NextDouble());
                    if (emittingAtEdge)
                    {
                        for (var attempt = 0; attempt < 4; attempt++)
                        {
                            spark.Position = edgePoint((float)random.NextDouble() * Mathf.PI * 2f);
                            if (view.Contains(spark.Position)) break;
                        }
                        spark.Visible = view.Contains(spark.Position);
                    }
                    else
                    {
                        spark.Position = new Vector2(view.xMin + view.width * (float)random.NextDouble(), view.yMin + view.height * (float)random.NextDouble());
                        spark.Visible = insideField(spark.Position);
                    }
                }
                if (spark.Visible && !emittingAtEdge && !insideField(spark.Position)) spark.Visible = false;
                spark.Renderer.enabled = spark.Visible;
                if (!spark.Visible) continue;
                var t = spark.Age / spark.Life;
                // 점 → 십자 → 큰 별 → 십자로 커졌다 작아진다.
                var frame = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(Mathf.Sin(t * Mathf.PI) * frames.Length));
                spark.Renderer.sprite = frames[Mathf.Max(0, frame)];
                var c = color;
                c.a *= Mathf.Sin(t * Mathf.PI);
                if (emittingAtEdge)
                {
                    // A short bright flame stretches upward, then shrinks into a violet ember.
                    var height = Mathf.Lerp(3.2f, 1f, t);
                    spark.Renderer.transform.localScale = new Vector3(.85f, height, 1f);
                    c = Color.Lerp(new Color(.88f, .63f, 1f, c.a), c, t);
                }
                spark.Renderer.color = c;
                spark.Renderer.transform.position = spark.Position + Vector2.up * (drift * spark.Age);
            }
        }

        public void HideAll()
        {
            foreach (var spark in sparks) { spark.Visible = false; if (spark.Renderer != null) spark.Renderer.enabled = false; }
        }

        public void Destroy()
        {
            if (root == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
