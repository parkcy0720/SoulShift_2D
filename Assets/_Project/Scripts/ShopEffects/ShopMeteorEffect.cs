using System;
using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace SoulShift.ShopEffects
{
    /// <summary>
    /// 상점 메테오 실행기(#417). <see cref="Cast"/>를 부르면 카메라 화면 안 무작위 위치에 운석 N개가 간격을 두고 떨어지고,
    /// 착탄할 때마다 폭발 반경 안의 적·보스가 같은 피해를 받는다. 운석 본체(지름 1유닛)는 표시용이며 피해는 폭발에만 있다.
    /// 대상은 EnemyHealth를 가진 일반 적 4종·잡몹·보스다(보스도 같은 피해). 정신 지배로 아군이 된 잡몹과 플레이어는 맞지 않는다.
    /// 영혼 상태에서도 쓸 수 있도록 플레이어 상태를 읽지 않는다.
    /// 시간은 scaled deltaTime이고 timeScale 0이면 진행하지 않는다(GameFlow.Pause·선택창·상점이 timeScale을 0으로 둔다).
    /// 구매·슬롯(C #414)과 상점 틀(D #413)은 이 클래스의 공개 진입점(Cast)만 부르면 된다. 수치는 모두 시험값(TBD)이다.
    /// 운석·폭발 표시는 자리 표시자 원이다(아트 #431에서 교체).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopMeteorEffect : MonoBehaviour
    {
        [Header("시험값 (TC-43, TBD)")]
        [SerializeField, Min(1)] private int meteorCount = ShopMeteorRules.DefaultMeteorCount;
        [SerializeField, Min(0f), Tooltip("운석이 나타나는 간격(초)")] private float spawnInterval = ShopMeteorRules.DefaultSpawnInterval;
        [SerializeField, Min(0.01f), Tooltip("폭발 반경(유닛). 대상 충돌체가 이 원과 겹치면 맞는다")] private float blastRadius = ShopMeteorRules.DefaultBlastRadius;
        [SerializeField, Min(0.01f), Tooltip("폭발 1회 피해. 일반 적과 보스에 같다")] private float damage = ShopMeteorRules.DefaultDamage;

        [Header("표시 (자리 표시자, 아트 #431에서 교체)")]
        [SerializeField, Min(0.01f), Tooltip("운석 본체 지름(유닛). 표시용이며 피해 판정에는 쓰지 않는다")] private float bodyDiameter = ShopMeteorRules.DefaultBodyDiameter;
        [SerializeField, Min(0f), Tooltip("운석이 나타나서 착탄할 때까지(초)")] private float fallSeconds = ShopMeteorRules.DefaultFallSeconds;
        [SerializeField, Min(0f), Tooltip("운석이 떨어지기 시작하는 높이(유닛)")] private float fallHeight = 6f;
        [SerializeField, Min(0f), Tooltip("화면 가장자리에서 안쪽으로 띄우는 거리(유닛)")] private float edgeMargin = ShopMeteorRules.DefaultEdgeMargin;
        [SerializeField] private Color meteorColor = new Color(1f, 0.45f, 0.1f, 1f);
        [SerializeField] private Color blastColor = new Color(1f, 0.6f, 0.15f, 0.6f);
        [SerializeField, Min(0.01f)] private float blastFlashSeconds = 0.25f;
        [SerializeField] private int sortingOrder = 60;

        [Header("대상")]
        [SerializeField, Tooltip("폭발 판정에 쓰는 레이어. 적이 아닌 대상은 EnemyHealth가 없어 어차피 맞지 않는다")] private LayerMask targetLayers = ~0;
        [SerializeField, Tooltip("비우면 Camera.main의 정사영 범위를 읽는다(읽기 전용)")] private Camera viewCamera;

        // 메테오 에셋(#431): Resources/shop_meteor_fall(떨어지는 운석 6프레임, 반복)과 shop_meteor_impact(폭발 5프레임, 1회). 없으면 아래 자리 표시 원을 쓴다.
        public const string FallSheet = "shop_meteor_fall";
        public const string ImpactSheet = "shop_meteor_impact";
        private const float FallFps = 14f;
        private const float ImpactFps = 13f;
        private const float FallBodyFraction = 0.42f; // 시트에서 바위 부분이 차지하는 가로 비율. 바위가 bodyDiameter가 되도록 맞춘다.
        private const float ImpactFillFraction = 0.85f; // 폭발 연출이 프레임 가로에서 차지하는 비율. 연출이 blastRadius 원에 가깝게 맞춘다.

        private Sprite[] fallFrames;
        private Sprite[] impactFrames;
        private Sprite shockwave;
        private bool framesLoaded;

        private sealed class Meteor
        {
            public Vector2 Target;
            public float Remaining;
            public Transform Visual;
            public SpriteRenderer Renderer;
        }

        private sealed class Run
        {
            public float Elapsed;
            public int Spawned;
            public readonly List<Meteor> InFlight = new List<Meteor>(8);
        }

        private readonly List<Run> runs = new List<Run>(2);
        private readonly List<ShopEffectFlash> flashes = new List<ShopEffectFlash>(8);
        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
        private readonly List<EnemyHealth> victims = new List<EnemyHealth>(16);
        private readonly HashSet<EnemyHealth> seen = new HashSet<EnemyHealth>();
        private Func<float> random01 = DefaultRandom;

        /// <summary>착탄(폭발)할 때마다 폭발 중심과 이번 폭발이 피해를 준 대상 수로 불린다.</summary>
        public event Action<Vector2, int> Exploded;

        /// <summary>
        /// 컴포넌트가 켜질 때마다 불린다. Core를 참조하지 않는 이 어셈블리 대신 Integration이 새 런 정리 연결을 자동 설치하는 접점이다.
        /// </summary>
        public static event Action<ShopMeteorEffect> Enabled;

        public int MeteorCount => meteorCount;
        public float SpawnInterval => spawnInterval;
        public float BlastRadius => blastRadius;
        public float Damage => damage;
        public float BodyDiameter => bodyDiameter;

        /// <summary>진행 중인 사용 횟수(아직 다 떨어지지 않은 것).</summary>
        public int ActiveRunCount => runs.Count;

        /// <summary>낙하 위치 난수(0 이상 1 이하). 시험에서 고정값을 주입한다. null이면 기본 난수로 되돌린다.</summary>
        public void SetRandomSource(Func<float> source) => random01 = source ?? DefaultRandom;

        /// <summary>수치를 코드로 정한다(시험·상점 데이터 연결용). 잘못된 값이면 false를 돌려주고 바꾸지 않는다.</summary>
        public bool Configure(int count, float interval, float radius, float blastDamage, float fall = -1f)
        {
            var fallValue = fall < 0f ? fallSeconds : fall;
            if (!ShopMeteorRules.IsValidSettings(count, interval, radius, blastDamage, fallValue)) return false;
            meteorCount = count;
            spawnInterval = interval;
            blastRadius = radius;
            damage = blastDamage;
            fallSeconds = fallValue;
            return true;
        }

        /// <summary>
        /// 메테오를 시작한다. 이미 진행 중인 사용이 있어도 새로 하나 더 시작한다(겹쳐 쓰기 허용).
        /// 꺼져 있거나 설정이 잘못됐거나 카메라 화면 범위를 읽을 수 없으면 false.
        /// </summary>
        public bool Cast()
        {
            if (!isActiveAndEnabled
                || !ShopMeteorRules.IsValidSettings(meteorCount, spawnInterval, blastRadius, damage, fallSeconds)
                || !ShopMeteorRules.TryGetVisibleArea(ResolveCamera(), out _))
            {
                return false;
            }

            runs.Add(new Run());
            return true;
        }

        /// <summary>진행 중인 모든 운석과 폭발 표시를 폭발 없이 지운다(새 런·비활성·파괴).</summary>
        public void CancelAll()
        {
            for (var i = 0; i < runs.Count; i++)
            {
                foreach (var meteor in runs[i].InFlight) DestroyVisual(meteor);
            }

            runs.Clear();
            foreach (var flash in flashes)
            {
                if (flash != null) Object.Destroy(flash.gameObject);
            }

            flashes.Clear();
        }

        /// <summary>시간을 dt초 진행한다. Update가 scaled deltaTime으로 부른다(시험은 직접 불러 결정적으로 확인한다).</summary>
        public void Advance(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            for (var i = runs.Count - 1; i >= 0; i--)
            {
                var run = runs[i];
                run.Elapsed += dt;
                SpawnDue(run);
                TickMeteors(run, dt);
                if (run.Spawned >= meteorCount && run.InFlight.Count == 0) runs.RemoveAt(i);
            }
        }

        private void Update()
        {
            if (runs.Count == 0 || Time.timeScale <= 0f) return;
            Advance(Time.deltaTime);
        }

        private void OnEnable() => Enabled?.Invoke(this);

        private void OnDisable() => CancelAll();

        private void OnDestroy() => CancelAll();

        private void SpawnDue(Run run)
        {
            while (run.Spawned < meteorCount && run.Elapsed >= ShopMeteorRules.SpawnTime(run.Spawned, spawnInterval))
            {
                run.Spawned++;
                if (!ShopMeteorRules.TryGetVisibleArea(ResolveCamera(), out var area)
                    || !ShopMeteorRules.TryGetLandingPoint(area, edgeMargin, random01, out var point))
                {
                    continue; // 카메라가 사라진 순간의 운석은 건너뛴다.
                }

                var body = CreateVisual(point);
                run.InFlight.Add(new Meteor { Target = point, Remaining = fallSeconds, Visual = body, Renderer = created });
            }
        }

        private void TickMeteors(Run run, float dt)
        {
            for (var i = 0; i < run.InFlight.Count; i++)
            {
                var meteor = run.InFlight[i];
                meteor.Remaining -= dt;
                if (meteor.Remaining > 0f)
                {
                    UpdateVisual(meteor);
                    continue;
                }

                run.InFlight.RemoveAt(i--);
                DestroyVisual(meteor);
                Explode(meteor.Target);
            }
        }

        private void Explode(Vector2 center)
        {
            flashes.RemoveAll(flash => flash == null); // 자연 종료된 표시는 목록에서 뺀다
            LoadFrames();
            if (impactFrames != null)
            {
                flashes.Add(ShopEffectFlash.SpawnFrames(center, impactFrames, blastRadius * 2f / ImpactFillFraction,
                    impactFrames.Length / ImpactFps, sortingOrder));
            }
            else
            {
                flashes.Add(ShopEffectFlash.Spawn(center, blastColor, blastRadius * 0.4f, blastRadius * 2f, blastFlashSeconds, sortingOrder));
            }

            if (shockwave != null)
                flashes.Add(ShopEffectFlash.SpawnExpanding(center, shockwave, Color.white, blastRadius * .65f,
                    blastRadius * 2.25f, blastFlashSeconds, sortingOrder + 1));

            var hits = ApplyBlast(center);
            Exploded?.Invoke(center, hits);
        }

        private int ApplyBlast(Vector2 center)
        {
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = targetLayers };
            overlaps.Clear();
            victims.Clear();
            seen.Clear();
            Physics2D.OverlapCircle(center, blastRadius, filter, overlaps);
            foreach (var collider in overlaps)
            {
                if (collider == null) continue;
                var health = collider.GetComponentInParent<EnemyHealth>();
                if (health == null || !seen.Add(health) || !IsEligible(health)) continue;
                victims.Add(health);
            }

            // 피해로 사망·파괴가 일어나도 순회가 깨지지 않게 먼저 모은 뒤 적용한다.
            var info = new DamageInfo(damage, gameObject, ImpactStyle.Heavy);
            var applied = 0;
            foreach (var health in victims)
            {
                if (health != null && health.TryTakeDamage(info)) applied++;
            }

            overlaps.Clear();
            victims.Clear();
            seen.Clear();
            return applied;
        }

        private static bool IsEligible(EnemyHealth health)
        {
            var status = health.GetComponent<EnemyStatusEffects>();
            return ShopMeteorRules.IsEligibleTarget(health.IsAlive, status != null && status.IsAlly);
        }

        private Camera ResolveCamera() => viewCamera != null ? viewCamera : Camera.main;

        private Transform CreateVisual(Vector2 target)
        {
            LoadFrames();
            var go = new GameObject("ShopMeteorBody");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder + 1;
            go.transform.position = target + Vector2.up * fallHeight;
            if (fallFrames != null)
            {
                renderer.sprite = fallFrames[0];
                var scale = bodyDiameter / (fallFrames[0].bounds.size.x * FallBodyFraction);
                go.transform.localScale = new Vector3(scale, scale, 1f);
            }
            else
            {
                renderer.sprite = ShopEffectFlash.CircleSprite;
                renderer.color = meteorColor;
                go.transform.localScale = new Vector3(bodyDiameter, bodyDiameter, 1f);
            }

            created = renderer;
            return go.transform;
        }

        private SpriteRenderer created;

        private void UpdateVisual(Meteor meteor)
        {
            if (meteor.Visual == null) return;
            var t = fallSeconds <= 0f ? 1f : 1f - Mathf.Clamp01(meteor.Remaining / fallSeconds);
            meteor.Visual.position = Vector2.Lerp(meteor.Target + Vector2.up * fallHeight, meteor.Target, t);
            if (fallFrames != null && meteor.Renderer != null)
            {
                var elapsed = fallSeconds - meteor.Remaining;
                meteor.Renderer.sprite = fallFrames[Mathf.FloorToInt(Mathf.Max(0f, elapsed) * FallFps) % fallFrames.Length];
            }
        }

        // 프레임은 처음 쓸 때 한 번 읽는다. 시트 안 스프라이트 이름(_00, _01, …) 순서로 정렬한다. 못 찾으면 null로 두고 자리 표시를 쓴다.
        private void LoadFrames()
        {
            if (framesLoaded) return;

            framesLoaded = true;
            fallFrames = LoadSheet(FallSheet);
            impactFrames = LoadSheet(ImpactSheet);
            shockwave = Resources.Load<Sprite>("shop_meteor_shockwave");
        }

        private static Sprite[] LoadSheet(string sheetName)
        {
            var frames = Resources.LoadAll<Sprite>(sheetName);
            if (frames.Length == 0) return null;

            Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        private static void DestroyVisual(Meteor meteor)
        {
            if (meteor.Visual != null) Object.Destroy(meteor.Visual.gameObject);
        }

        private static float DefaultRandom() => Random.value;
    }
}
