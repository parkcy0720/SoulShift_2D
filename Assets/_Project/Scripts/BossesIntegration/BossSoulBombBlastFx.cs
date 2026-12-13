using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 폭탄 폭발 그림(#505). 실제로 폭발한 구체 위치에서 7프레임을 한 번 재생하고 스스로 사라진다.
    /// 그림 지름은 폭발 지름(반지름 x 2)에 맞춘다(기본 4유닛 = 128px / 32 PPU). 표시만 하고 판정은 모른다.
    /// 시간은 Time.time이라 일시정지(timeScale 0) 중에는 멈춘다. 패턴 취소·보스 사망·재시작은 패턴이 Remove로 지운다.
    /// </summary>
    internal sealed class BossSoulBombBlastFx : MonoBehaviour
    {
        public const string ObjectName = "SoulBombBlast";

        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float startTime;

        /// <summary>position에 지름 diameter로 폭발 그림을 만든다. 그림이 없으면 null.</summary>
        public static BossSoulBombBlastFx Play(Vector3 position, float diameter, int sortingLayerId, int sortingOrder)
        {
            var frames = BossSoulBombArt.LoadBlastFrames();
            if (frames == null)
            {
                return null;
            }

            var go = new GameObject(ObjectName);
            go.transform.position = position;
            float width = frames[0].bounds.size.x;
            float scale = width > 0.0001f ? Mathf.Max(0.01f, diameter) / width : 1f;
            go.transform.localScale = new Vector3(scale, scale, 1f);

            var fx = go.AddComponent<BossSoulBombBlastFx>();
            fx.frames = frames;
            fx.startTime = Time.time;
            fx.spriteRenderer = go.AddComponent<SpriteRenderer>();
            fx.spriteRenderer.sprite = frames[0];
            fx.spriteRenderer.sortingLayerID = sortingLayerId;
            fx.spriteRenderer.sortingOrder = sortingOrder;
            return fx;
        }

        /// <summary>바로 지운다(패턴 취소·보스 사망·재시작).</summary>
        public void Remove()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Update()
        {
            int index = Mathf.FloorToInt((Time.time - startTime) * BossSoulBombArt.BlastFps);
            if (index >= frames.Length)
            {
                Remove();
                return;
            }

            spriteRenderer.sprite = frames[Mathf.Max(0, index)];
        }
    }
}
