using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 영혼 구체(영혼 폭탄, 제안, 팀 합의 대기). 보스와 별도 GameObject인 소환물이다.
    /// 분신(BossShadowClone)과 같은 구조: EnemyHealth·EnemyLifecycle2D·EnemyBrain2D·EnemyCorpse·MobDropOnDeath·IPossessableCorpse가 없으므로
    /// 처치 수·코인/드롭·시체·빙의 대상에 들어가지 않는다. 파괴(체력 0)되면 폭발 없이 아무 이벤트 없이 자기만 사라진다.
    /// IDamageable과 트리거 충돌체가 있어 플레이어 자동 공격(PlayerAutoAttackController·PlayerProjectileLauncher)의 표적이 된다.
    /// 이동·폭발 시점은 BossSoulBombPattern이 정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossSoulOrb : MonoBehaviour, IDamageable
    {
        private static Sprite circleSprite;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(8);
        private CircleCollider2D body;
        private float health;
        private Sprite[] artFrames;
        private float artStartTime;
        private SpriteRenderer artRenderer;

        public bool IsAlive { get; private set; }
        public float CurrentHealth => health;
        public float MaxHealth { get; private set; }

        /// <summary>이미 폭발했는지(폭발은 구체당 1회).</summary>
        public bool HasExploded { get; private set; }

        /// <summary>폭발 예고가 시작돼 제자리에 멈춘 상태.</summary>
        public bool Armed { get; set; }

        /// <summary>폭발 예고 링(패턴이 만든 추가 예고). 구체가 사라질 때 패턴이 함께 지운다.</summary>
        public GameObject Telegraph { get; set; }

        public void Initialize(float maxHealth, float colliderRadius)
        {
            MaxHealth = Mathf.Max(0.01f, maxHealth);
            health = MaxHealth;
            IsAlive = true;
            HasExploded = false;
            Armed = false;
            if (body == null)
            {
                body = gameObject.AddComponent<CircleCollider2D>();
                body.isTrigger = true;
            }

            body.radius = Mathf.Max(0.05f, colliderRadius);
        }

        /// <summary>자리표시 도형(원)을 입힌다. 아트는 별도 이슈. 이미 렌더러가 있으면 색만 바꾼다.</summary>
        public void ApplyPlaceholderVisual(Color color, float diameter, int sortingLayerId, int sortingOrder)
        {
            var renderer = GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = gameObject.AddComponent<SpriteRenderer>();
            }

            renderer.sprite = CircleSprite();
            renderer.color = color;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            transform.localScale = new Vector3(diameter, diameter, 1f);
        }

        /// <summary>
        /// 구체 그림(#505, 32x32px 6프레임)을 입힌다. 표시 지름은 diameter(유닛)를 따른다.
        /// 그림을 못 찾으면 false이고, 호출한 쪽이 ApplyPlaceholderVisual로 되돌린다.
        /// </summary>
        public bool ApplyArtVisual(float diameter, int sortingLayerId, int sortingOrder)
        {
            var loaded = BossSoulBombArt.LoadOrbFrames();
            if (loaded == null)
            {
                return false;
            }

            artFrames = loaded;
            artStartTime = Time.time;
            var renderer = GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = gameObject.AddComponent<SpriteRenderer>();
            }

            renderer.sprite = artFrames[0];
            renderer.color = Color.white;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            // 충돌체 반지름은 로컬 0.5(= 월드 diameter / 2)이므로 그림 한 변이 1유닛이 되게 맞춘 뒤 지름만큼 키운다.
            float width = artFrames[0].bounds.size.x;
            float scale = width > 0.0001f ? Mathf.Max(0.01f, diameter) / width : diameter;
            transform.localScale = new Vector3(scale, scale, 1f);
            BossProjectileTrailFx.AttachHunter(renderer);
            return true;
        }

        /// <summary>폭발 그림이 구체와 같은 정렬에 그려지도록 현재 정렬 값을 읽는다. 렌더러가 없으면 0.</summary>
        public void GetSorting(out int sortingLayerId, out int sortingOrder)
        {
            var renderer = GetComponent<SpriteRenderer>();
            sortingLayerId = renderer != null ? renderer.sortingLayerID : 0;
            sortingOrder = renderer != null ? renderer.sortingOrder : 0;
        }

        // 그림 프레임을 시간으로 돌린다(일시정지 중에는 멈춘다). 그림을 쓰지 않는 구체는 아무것도 하지 않는다.
        private void Update()
        {
            if (artFrames == null || !IsAlive)
            {
                return;
            }

            if (artRenderer == null)
            {
                artRenderer = GetComponent<SpriteRenderer>();
            }

            if (artRenderer != null)
            {
                int index = Mathf.FloorToInt((Time.time - artStartTime) * BossSoulBombArt.OrbFps) % artFrames.Length;
                artRenderer.sprite = artFrames[Mathf.Max(0, index)];
                var halo = transform.Find("ProjectileHalo");
                if (halo != null)
                {
                    // 예고 중 잔광 박동만 빨라진다. 중심 탄·충돌체의 배율은 바꾸지 않는다.
                    float pulse = 1.45f + .1f * Mathf.Sin((Time.time - artStartTime) * (Armed ? 22f : 6f));
                    halo.localScale = Vector3.one * pulse;
                }
            }
        }

        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!IsAlive || !damage.IsValid)
            {
                return false;
            }

            health = Mathf.Max(0f, health - damage.Amount);
            if (health <= 0f)
            {
                Remove();
            }

            return true;
        }

        /// <summary>사라진다(파괴·폭발 뒤·패턴 취소). 이벤트·드롭·시체 없음.</summary>
        public void Remove()
        {
            IsAlive = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        /// <summary>
        /// 폭발 판정: 구체 위치 반지름 안의 플레이어에게 피해를 한 번 주고 true. 이미 폭발했으면 false.
        /// 영혼·무적으로 피해가 무시돼도 폭발한 것으로 본다(PlayerStateController.TakeDamage가 판정).
        /// 구체의 플레이어 피해 호출 지점은 여기 한 곳이다(공격자 인자 source는 보스 오브젝트). 콜백·람다 없음.
        /// </summary>
        public bool TryExplode(float radius, float damage, GameObject source)
        {
            if (!IsAlive || HasExploded)
            {
                return false;
            }

            HasExploded = true;
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            Physics2D.OverlapCircle(transform.position, radius, filter, overlaps);
            PlayerStateController hit = null;
            for (int i = 0; i < overlaps.Count && hit == null; i++)
            {
                hit = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
            }

            overlaps.Clear();
            if (hit != null)
            {
                if (hit.TakeDamage(damage, source))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.SoulBomb);
                }
            }

            return true;
        }

        private static Sprite CircleSprite()
        {
            if (circleSprite != null)
            {
                return circleSprite;
            }

            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "BossSoulOrbCircle" };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                    float alpha = Mathf.Clamp01((1f - d) * 6f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            circleSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            circleSprite.name = "BossSoulOrbCircle";
            return circleSprite;
        }
    }
}
