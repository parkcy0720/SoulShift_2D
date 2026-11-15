using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 사슬의 임시 표현(제안, 팀 합의 대기). 아트 에셋이 없어 LineRenderer 한 줄(단색 + 둥근 끝)로 두 점 사이를 이어 그린다.
    /// 사슬 회전(#351)이 쓰고, 사슬 당기기(#350, W2-2)도 같은 컴포넌트를 쓴다: Create로 만들고 SetEndpoints로 두 점을 갱신하고 Dispose로 지운다.
    /// 판정·피해는 모른다(표현만). 일시정지 중에는 호출하는 쪽이 갱신하지 않으므로 그대로 멈춰 보인다.
    /// 나중에 아트가 오면 이 컴포넌트의 그리기만 스프라이트로 바꾸면 되고 호출하는 패턴은 고치지 않아도 된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChainVisual : MonoBehaviour
    {
        public const string ObjectName = "BossChainVisual";

        private static readonly Color DefaultColor = new Color(0.62f, 0.64f, 0.7f, 1f);

        private LineRenderer line;
        private Material material;

        /// <summary>지금 화면에 보이는가.</summary>
        public bool IsVisible => line != null && line.enabled;

        public Vector2 From { get; private set; }
        public Vector2 To { get; private set; }

        /// <summary>
        /// 사슬 표현 하나를 만든다. scene을 주면 그 Scene으로 옮긴다(보스와 같은 Scene에 둬 Scene 전환 때 같이 정리되게).
        /// width는 선 굵기(월드 유닛), sortingOrder는 몸체보다 앞에 보이게 하는 값이다.
        /// </summary>
        public static BossChainVisual Create(Scene scene, float width = 0.3f, int sortingOrder = 20)
        {
            var go = new GameObject(ObjectName);
            if (scene.IsValid() && go.scene != scene)
            {
                SceneManager.MoveGameObjectToScene(go, scene);
            }

            var visual = go.AddComponent<BossChainVisual>();
            visual.Build(width, sortingOrder);
            return visual;
        }

        private void Build(float width, int sortingOrder)
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.numCapVertices = 4;
            line.alignment = LineAlignment.View;
            line.sortingOrder = sortingOrder;
            line.startWidth = line.endWidth = Mathf.Max(0.01f, width);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                material = new Material(shader) { name = "BossChainVisualMaterial" };
                line.sharedMaterial = material;
            }

            SetColor(DefaultColor);
        }

        public void SetColor(Color color)
        {
            if (line == null)
            {
                return;
            }

            line.startColor = line.endColor = color;
        }

        public void SetWidth(float width)
        {
            if (line != null)
            {
                line.startWidth = line.endWidth = Mathf.Max(0.01f, width);
            }
        }

        /// <summary>사슬의 두 끝을 월드 좌표로 정한다(from = 보스 쪽, to = 끝).</summary>
        public void SetEndpoints(Vector2 from, Vector2 to)
        {
            From = from;
            To = to;
            if (line == null)
            {
                return;
            }

            line.SetPosition(0, new Vector3(from.x, from.y, 0f));
            line.SetPosition(1, new Vector3(to.x, to.y, 0f));
        }

        public void SetVisible(bool visible)
        {
            if (line != null)
            {
                line.enabled = visible;
            }
        }

        /// <summary>
        /// 사슬을 지운다. Destroy는 프레임 끝에 일어나므로 같은 프레임에 겹쳐 보이지 않게 먼저 끈다. null·이미 지운 것은 무시한다.
        /// </summary>
        public static void Dispose(BossChainVisual visual)
        {
            if (visual == null)
            {
                return;
            }

            visual.gameObject.SetActive(false);
            Destroy(visual.gameObject);
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material);
            }
        }
    }
}
