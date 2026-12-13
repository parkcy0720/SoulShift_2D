using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Mobs
{
    /// <summary>
    /// 잡몹을 엘리트로 만든다(#629, 회의 [27-24]): 크기 1.5배·체력 5배·공격력 3배·스킬 쿨타임 2.5초·빙의 불가(#677, AD4-01·AD-Q57). 기존 적 그림에 외곽선과 소멸 연출을 적용한다.
    /// 수치는 AD-Q57 확정값이며 Inspector에서 조정할 수 있다. 생성 시점·수량(웨이브 이벤트)은 B·D 담당이며,
    /// 이 컴포넌트는 생성된 잡몹에 <see cref="ApplyElite"/>를 호출받기만 한다.
    /// 빙의 불가: 엘리트는 시체를 남기지 않고 사라진다. EnemyLifecycle2D가 만든 시체를 이 컴포넌트가 같은 프레임에 즉시 소비·제거하므로
    /// 빙의 대상에 잡히지 않는다(B 소유 코드는 수정하지 않는다). 사망 위치·종류는 <see cref="EliteDied"/>로 C(코인 주머니, #679)에 전달한다.
    /// 빨간 외곽선은 Resources의 공용 머티리얼을 런타임에 연결해 켜고 끈다(<see cref="SetOutline"/>).
    /// 체력·공격력은 기존 <see cref="EnemyLifecycle2D.ApplyDifficulty"/>를 그대로 쓰므로 공용 적 코드는 바꾸지 않는다.
    /// 크기는 루트 localScale을 키워 스프라이트·충돌체·자식 연출이 함께 커진다. 체력바는 자체 보정으로 크기가 일정하다.
    /// 크기 배율은 누적되지 않고 처음 크기 기준으로 덮어쓴다. 체력·공격력 배율은 엘리트가 되기 직전의 난이도 배율에 곱하며 재호출해도 누적되지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobElite : MonoBehaviour
    {
        [Header("엘리트 배율 (AD-Q57 확정, 수량은 B 웨이브와 협의)")]
        [SerializeField, Min(0.1f), Tooltip("루트 크기 배율. 스프라이트·충돌체가 함께 커진다.")]
        private float sizeMultiplier = 1.5f;
        [SerializeField, Min(0.01f), Tooltip("최대 체력 배율. 생성 때 적용된 난이도 배율에 곱한다.")]
        private float healthMultiplier = 5f;
        [SerializeField, Min(0f), Tooltip("공격력 배율. 생성 때 적용된 난이도 배율에 곱한다.")]
        private float damageMultiplier = 3f;
        [SerializeField, Min(0f), Tooltip("엘리트 적 스킬 쿨타임(초). 0이면 스킬 정의 값을 쓴다.")]
        private float skillCooldownSeconds = 2.5f;

        [Header("엘리트 표시")]
        [SerializeField, Tooltip("비어 있으면 EliteFx/EliteOutline을 런타임에 불러온다. B 프리팹 수정 불필요.")]
        private Material outlineMaterial;
        [SerializeField, Tooltip("선택적 소멸 사운드 슬롯. 이번 작업에서는 무음이며 재생 연결은 후속 작업이다.")]
        private AudioClip deathSound;

        private SpriteRenderer[] outlineRenderers = System.Array.Empty<SpriteRenderer>();
        private Material[] outlineBaseMaterials = System.Array.Empty<Material>();
        private MaterialPropertyBlock outlineProperties;
        private bool outlineOn;
        private bool deathHandled;
        private static readonly int UvRectId = Shader.PropertyToID("_EliteUVRect");

        private Vector3 baseScale;
        private bool baseScaleCaptured;
        private float baseHealthMultiplier = 1f;
        private float baseDamageMultiplier = 1f;
        private bool difficultyCaptured;

        /// <summary>엘리트가 죽은 위치·종류(EnemyDefinition.Id). 코인 주머니(C, #679)가 구독한다. 일반 사망 이벤트(EnemyDeathEvents)와 별개다.</summary>
        public static event System.Action<string, Vector3> EliteDied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetEvents() => EliteDied = null;

        private EnemyHealth subscribedHealth;

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (subscribedHealth != null) subscribedHealth.Died -= OnEliteDied;
            subscribedHealth = null;
        }

        // EnemyLifecycle2D.OnDied(먼저 구독)가 시체를 만든 뒤 호출된다. 시체를 소비해 즉시 제거하고 C에 알린다.
        private void OnEliteDied(EnemyDeathInfo info)
        {
            var lifecycle = GetComponent<EnemyLifecycle2D>();
            var corpse = lifecycle != null ? lifecycle.Corpse : null;
            if (deathHandled) return;
            deathHandled = true;
            PlayDeathFx(info.Position);
            if (corpse != null && corpse.IsAvailable)
            {
                corpse.TryConsume();
            }
            EliteDied?.Invoke(info.EnemyId, info.Position);
        }

        public bool IsElite { get; private set; }
        public float SizeMultiplier => sizeMultiplier;
        public float HealthMultiplier => healthMultiplier;
        public float DamageMultiplier => damageMultiplier;
        public float SkillCooldownSeconds => skillCooldownSeconds;

        /// <summary>오브젝트가 엘리트로 적용된 상태인지. 빙의 어댑터가 쓴다.</summary>
        public static bool IsEliteObject(GameObject target)
        {
            return target != null && target.TryGetComponent<MobElite>(out var elite) && elite.IsElite;
        }

        /// <summary>몸 그림에만 외곽선을 적용한다. 끄면 원래 머티리얼로 복원하며 색조는 바꾸지 않는다.</summary>
        public void SetOutline(bool on)
        {
            if (on == outlineOn) return;
            if (on)
            {
                if (outlineMaterial == null) outlineMaterial = Resources.Load<Material>("EliteFx/EliteOutline");
                if (outlineMaterial == null) return;
                // 체력바·그림자·스킬 자식에는 외곽선을 입히지 않는다.
                var bodies = new System.Collections.Generic.List<SpriteRenderer>();
                foreach (var animator in GetComponentsInChildren<EnemyAnimator2D>(true))
                    if (animator.TryGetComponent<SpriteRenderer>(out var body)) bodies.Add(body);
                if (bodies.Count == 0)
                {
                    var body = GetComponentInChildren<SpriteRenderer>(true);
                    if (body != null) bodies.Add(body);
                }
                outlineRenderers = bodies.ToArray();
                outlineBaseMaterials = new Material[outlineRenderers.Length];
                for (var i = 0; i < outlineRenderers.Length; i++)
                {
                    outlineBaseMaterials[i] = outlineRenderers[i].sharedMaterial;
                    outlineRenderers[i].sharedMaterial = outlineMaterial;
                }
            }
            else
            {
                for (var i = 0; i < outlineRenderers.Length; i++)
                    if (outlineRenderers[i] != null) outlineRenderers[i].sharedMaterial = outlineBaseMaterials[i];
            }
            outlineOn = on;
            LateUpdate();
        }

        // Animator가 프레임을 바꾼 뒤 현재 셀의 UV만 허용한다. 이웃 방향/프레임의 알파가 새어 나오지 않는다.
        private void LateUpdate()
        {
            if (!outlineOn) return;
            if (outlineProperties == null) outlineProperties = new MaterialPropertyBlock();
            foreach (var renderer in outlineRenderers)
            {
                if (renderer == null || renderer.sprite == null) continue;
                var sprite = renderer.sprite;
                var rect = sprite.textureRect;
                var texture = sprite.texture;
                renderer.GetPropertyBlock(outlineProperties);
                outlineProperties.SetVector(UvRectId, new Vector4(rect.xMin / texture.width, rect.yMin / texture.height,
                    rect.xMax / texture.width, rect.yMax / texture.height));
                renderer.SetPropertyBlock(outlineProperties);
            }
        }

        private void PlayDeathFx(Vector3 position)
        {
            var frames = Resources.LoadAll<Sprite>("EliteFx/EliteVanish");
            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            var source = outlineRenderers.Length > 0 ? outlineRenderers[0] : GetComponentInChildren<SpriteRenderer>();
            // 128px 시트를 실제 엘리트 몸 폭에 맞춘다. 본체가 사라져도 독립 재생한다.
            var width = source != null ? Mathf.Max(source.bounds.size.x, source.bounds.size.y) : 3f;
            var fx = SoulShift.Integration.BossSpriteFx.Play(frames, 20f, position, width / 4f,
                source != null ? source.sortingLayerID : 0, source != null ? source.sortingOrder + 2 : 2, gameObject.scene);
            if (fx != null) fx.gameObject.name = "EliteVanishFx";
        }

        /// <summary>
        /// 이 잡몹을 엘리트로 바꾼다. 생성 직후 호출을 가정한다. 이미 엘리트면 같은 값으로 다시 맞출 뿐 누적되지 않는다.
        /// 체력·공격력을 적용하지 못하면(사망·비정상 배율) 크기도 바꾸지 않고 false를 돌려준다.
        /// </summary>
        public bool ApplyElite()
        {
            var lifecycle = GetComponent<EnemyLifecycle2D>();
            if (lifecycle == null || sizeMultiplier <= 0f || damageMultiplier <= 0f)
            {
                return false;
            }

            // 생성할 때 이미 시간 구간·분당 난이도 배율이 적용돼 있다. ApplyDifficulty는 곱하지 않고 덮어쓰므로,
            // 엘리트가 되기 직전의 배율을 한 번만 저장해 두고 엘리트 배율과 곱한다(재호출해도 누적되지 않는다).
            var priorHealth = difficultyCaptured ? baseHealthMultiplier : lifecycle.HealthMultiplier;
            var priorDamage = difficultyCaptured ? baseDamageMultiplier : lifecycle.DamageMultiplier;
            if (!lifecycle.ApplyDifficulty(priorHealth * healthMultiplier, priorDamage * damageMultiplier))
            {
                return false;
            }

            if (!difficultyCaptured)
            {
                baseHealthMultiplier = priorHealth;
                baseDamageMultiplier = priorDamage;
                difficultyCaptured = true;
            }

            if (!baseScaleCaptured)
            {
                baseScale = transform.localScale;
                baseScaleCaptured = true;
            }

            transform.localScale = baseScale * sizeMultiplier;
            var skillSource = GetComponentInChildren<SoulShift.Integration.EnemyStatusAwareSkillSource>(true);
            if (skillSource != null) skillSource.CooldownSecondsOverride = skillCooldownSeconds;
            IsElite = true;
            if (subscribedHealth == null && lifecycle.Health != null)
            {
                subscribedHealth = lifecycle.Health;
                subscribedHealth.Died += OnEliteDied;
            }
            SetOutline(true);
            return true;
        }

        /// <summary>
        /// 웨이브 이벤트가 쓰는 진입점. 잡몹에 <see cref="MobElite"/>가 없으면 붙인 뒤 <see cref="ApplyElite()"/>를 호출한다.
        /// 대상이 null이거나 이미 죽었으면 아무것도 바꾸지 않고 false를 돌려준다.
        /// </summary>
        public static bool MakeElite(GameObject mob)
        {
            if (mob == null)
            {
                return false;
            }

            var elite = mob.GetComponent<MobElite>();
            if (elite == null)
            {
                elite = mob.AddComponent<MobElite>();
            }

            return elite.ApplyElite();
        }

        /// <summary>배율을 코드에서 정해 적용한다(웨이브 이벤트가 값을 직접 줄 때). Inspector 값도 함께 바뀐다.</summary>
        public bool ApplyElite(float size, float health, float damage)
        {
            sizeMultiplier = Mathf.Max(0.1f, size);
            healthMultiplier = Mathf.Max(0.01f, health);
            damageMultiplier = Mathf.Max(0f, damage);
            return ApplyElite();
        }
    }
}
