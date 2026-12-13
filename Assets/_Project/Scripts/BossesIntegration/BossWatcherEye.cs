using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 감시안(#355) 눈알 오브젝트. 보스 패턴(BossWatcherEyesPattern)이 만들고 지우는 표시 전용 오브젝트다(제안, 팀 합의 대기).
    /// 체력·충돌체·EnemyLifecycle2D가 없다: 플레이어 스킬·근접 공격의 대상이 아니고, 일반 적 처치 수·드롭·아군 전환 규칙(#332)에 걸리지 않는다.
    /// 스스로 움직이거나 시간을 세지 않는다(시간은 패턴 모듈이 게이트를 통과한 Tick으로만 흐른다) — 일시정지 중에는 모양도 멈춘다.
    /// 아트가 아직 없어 임시 도형(흰자·눈동자)을 코드로 만든다. 실제 아트가 오면 SpriteRenderer의 스프라이트만 바꾸면 된다(TBD, A 담당).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossWatcherEye : MonoBehaviour
    {
        private const int TextureSize = 32;
        private static Sprite sharedSprite;

        private SpriteRenderer spriteRenderer;
        private SoulShift.Player.SpriteLoopFx art;
        private float baseScale = 1f;

        /// <summary>충전 정도(0~1). 1에 가까울수록 붉고 조금 커진다. 테스트·표시용.</summary>
        public float Charge { get; private set; }

        public static BossWatcherEye Create(Vector2 position, float scale, UnityEngine.SceneManagement.Scene scene)
        {
            var go = new GameObject("BossWatcherEye");
            go.transform.position = position;
            if (scene.IsValid() && go.scene != scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
            }

            var eye = go.AddComponent<BossWatcherEye>();
            eye.baseScale = Mathf.Max(0.1f, scale);
            eye.spriteRenderer = go.AddComponent<SpriteRenderer>();
            eye.spriteRenderer.sprite = SharedSprite();
            eye.spriteRenderer.sortingOrder = 5;
            // 시트가 있으면 임시 도형을 숨기고 깜빡임 루프로 바꾼다. 없으면 임시 도형이 그대로 남는다.
            eye.art = SoulShift.Player.BossAttackVfx.SkinWatcherEye(go);
            eye.SetCharge(0f);
            return eye;
        }

        /// <summary>충전 정도를 정한다(0~1).</summary>
        public void SetCharge(float value)
        {
            Charge = Mathf.Clamp01(value);
            if (spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.color = Color.Lerp(Color.white, new Color(1f, 0.3f, 0.3f, 1f), Charge);
            if (art != null) art.SetColor(spriteRenderer.color);
            transform.localScale = Vector3.one * (baseScale * (1f + 0.25f * Charge));
        }

        // 32×32 흰 원 + 어두운 눈동자. PPU 32라 지름 1유닛이다.
        private static Sprite SharedSprite()
        {
            if (sharedSprite != null)
            {
                return sharedSprite;
            }

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "BossWatcherEyeTexture" };
            var center = (TextureSize - 1) * 0.5f;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    Color color;
                    if (distance > TextureSize * 0.5f)
                    {
                        color = new Color(0f, 0f, 0f, 0f);
                    }
                    else if (distance < TextureSize * 0.18f)
                    {
                        color = new Color(0.1f, 0.05f, 0.2f, 1f);
                    }
                    else
                    {
                        color = new Color(0.95f, 0.9f, 1f, 1f);
                    }

                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            sharedSprite = Sprite.Create(texture, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f), TextureSize);
            sharedSprite.name = "BossWatcherEyeSprite";
            return sharedSprite;
        }
    }
}
