using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>피해 확정 알림을 받아 연출만 재생한다. HP·이동·공격·게임 시간에는 관여하지 않는다.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(12000)]
    public sealed class CombatImpactFeedback : MonoBehaviour
    {
        [Header("타격감 — 테스트 후 조절할 초기값")]
        [SerializeField] private bool feedbackEnabled = true;
        [SerializeField, Range(0.02f, 0.2f)] private float flashSeconds = 0.05f;
        [Tooltip("몸체를 덮는 피격 색의 불투명도. 낮을수록 원래 캐릭터가 잘 보인다.")]
        [SerializeField, Range(0f, 1f)] private float flashOpacity = 0.22f;
        [Tooltip("같은 적의 연속 피격에서 플래시가 반복되는 최소 간격(초).")]
        [SerializeField, Min(0f)] private float flashInterval = 0.16f;
        [SerializeField, Range(0.08f, 0.6f)] private float sparkSeconds = 0.3f;
        [SerializeField, Range(0.5f, 3f)] private float sparkScale = 1.5f;
        [SerializeField, Range(0.5f, 3f)] private float sparkTravel = 1.5f;
        [Tooltip("대상보다 앞에 그리는 순서. 기존 공격 이펙트(100)에도 가려지지 않도록 120을 사용한다.")]
        [SerializeField] private int sparkSortingOffset = 120;
        [SerializeField, Range(0f, 1f)] private float soundVolume = 0.22f;
        [SerializeField, Min(0.02f)] private float soundInterval = 0.05f;
        [SerializeField] private bool heavyCameraShake = true;
        [SerializeField, Min(0.1f)] private float shakeInterval = 0.2f;
        [SerializeField, Range(4, 48)] private int maxBursts = 24;

        [Header("히트스톱 (시험값 — 플레이로 조절)")]
        [Tooltip("끄면 맞는 순간 멈추지 않는다(설정 화면 연결용).")]
        [SerializeField] private bool hitStopEnabled = true;
        [Tooltip("내 공격이 적에게 맞을 때 멈추는 시간(초). 영혼 공격은 흐름을 끊지 않도록 멈추지 않는다.")]
        [SerializeField, Range(0f, 0.1f)] private float hitStopSeconds = 0.03f;
        [SerializeField, Range(0f, 0.15f)] private float heavyHitStopSeconds = 0.05f;
        [Tooltip("내 공격으로 적을 처치할 때.")]
        [SerializeField, Range(0f, 0.2f)] private float killHitStopSeconds = 0.07f;
        [Tooltip("플레이어(육체)가 피해를 받을 때.")]
        [SerializeField, Range(0f, 0.15f)] private float hurtHitStopSeconds = 0.06f;
        [Tooltip("공격 히트스톱 사이의 최소 간격(실제 시간, 초). 연타·범위 공격에서 화면이 끊기지 않게 한다.")]
        [SerializeField, Min(0.05f)] private float hitStopMinInterval = 0.15f;
        [Tooltip("피격 히트스톱 사이의 최소 간격(실제 시간, 초).")]
        [SerializeField, Min(0.1f)] private float hurtHitStopMinInterval = 0.3f;
        [Tooltip("처치 히트스톱 사이의 최소 간격(실제 시간, 초). 잡몹을 연달아 처치할 때 시간이 자주 멈추지 않게 한다(임시값 0.5).")]
        [SerializeField, Min(0.15f)] private float killHitStopMinInterval = 0.5f;
        [SerializeField] private Material silhouetteMaterial;

        private sealed class Flash
        {
            public SpriteRenderer Source;
            public SpriteRenderer Overlay;
            public float Remaining;
            public float LastStartedAt = float.NegativeInfinity;
            public Color Color;
        }

        private sealed class Burst
        {
            public GameObject Root;
            public readonly SpriteRenderer[] Sparks = new SpriteRenderer[7];
            public readonly Vector2[] Velocity = new Vector2[7];
            public Vector2 Origin;
            public Color Color;
            public float Age;
            public float Duration;
            public float Size;
            public bool Active;
        }

        private readonly List<Flash> flashes = new List<Flash>();
        private readonly List<Burst> bursts = new List<Burst>();
        private PlayerStateController player;
        private GameFlow flow;
        private Camera view;
        private CameraShake shake;
        private GameObject effectsRoot;
        private Texture2D pixelTexture;
        private Sprite pixel;
        private float lastHp;
        private float nextSoundAt;
        private float nextShakeAt;
        private float lastHitStopAt = float.NegativeInfinity;
        private float lastHurtStopAt = float.NegativeInfinity;
        private float lastKillStopAt = float.NegativeInfinity;
        private float pendingHitStop;
        private PlayerHurtScreenFlash hurtFlash;
        private uint randomState = 8417;

        /// <summary>내 공격이 적에게 맞았을 때 멈출 시간(초). 영혼 공격이거나 내 공격이 아니면 0.</summary>
        public static float HitStopFor(bool fromPlayer, ImpactStyle style, bool lethal, float normal, float heavy, float kill)
        {
            if (!fromPlayer || style == ImpactStyle.Soul) return 0f;
            if (lethal) return kill;
            return style == ImpactStyle.Heavy ? heavy : normal;
        }

        public int ActiveBurstCount { get; private set; }
        public int AcceptedHitCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var state in FindObjectsByType<PlayerStateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (state.gameObject.scene == scene && state.GetComponent<CombatImpactFeedback>() == null)
                    state.gameObject.AddComponent<CombatImpactFeedback>();
        }

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            if (silhouetteMaterial == null)
                silhouetteMaterial = Resources.Load<Material>("CombatImpact/ImpactSilhouette");
            effectsRoot = new GameObject("CombatImpactEffects");
            SceneManager.MoveGameObjectToScene(effectsRoot, gameObject.scene);
            pixelTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            pixelTexture.SetPixel(0, 0, Color.white);
            pixelTexture.Apply();
            pixel = Sprite.Create(pixelTexture, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 32f);

        }

        private void OnEnable()
        {
            ImpactEvents.Accepted += OnImpact;
            if (player != null)
            {
                lastHp = player.CurrentHp;
                player.HpChanged += OnHpChanged;
                player.FormChanged += OnFormChanged;
            }
            BindFlow();
        }

        private void Start() => BindFlow();

        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += OnStateChanged;
            flow.RunResetRequested += Clear;
        }

        private bool CanPlay => feedbackEnabled && isActiveAndEnabled && Time.timeScale > 0f
            && (flow == null || flow.IsPlaying);

        private void OnImpact(GameObject target, DamageInfo damage, bool lethal)
        {
            if (!CanPlay || target == null || !IsVisible(target.transform.position)) return;
            var source = FindBodySprite(target);
            var center = source != null ? (Vector2)source.bounds.center : (Vector2)target.transform.position;
            var direction = damage.Source != null ? center - (Vector2)damage.Source.transform.position : Vector2.up;
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.up;
            var color = ColorFor(damage.Style);
            AcceptedHitCount++;
            // 마지막 타격은 기존 플래시도 끝내고 사망·시체 연출에 넘긴다.
            if (lethal)
                foreach (var flash in flashes)
                    if (flash.Source == source) { flash.Remaining = 0f; flash.Overlay.enabled = false; }
            if (!lethal && source != null)
                FlashSprite(source, Color.Lerp(color, new Color(0.65f, 0.7f, 0.75f), 0.35f));
            SpawnBurst(center, direction.normalized, color, damage.Style, lethal, source);
            if (lethal) EnemyDeathFx.TryPlay(target, source, center);
            // Keep the player's light attack audible: the generic hit/kill accent must not dominate it.
            var fromPlayer = damage.Source != null && damage.Source.GetComponent<PlayerStateController>() != null;
            PlaySound(lethal ? 5 : (int)damage.Style, fromPlayer ? (lethal ? .3f : .5f) : 1f);
            // 처치는 별도 간격(기본 0.5초)을 쓴다. 연속 처치로 timeScale 0 시간이 늘면 피해·회복이 자주 거절되기 때문이다.
            var stopSeconds = HitStopFor(fromPlayer, damage.Style, lethal, hitStopSeconds, heavyHitStopSeconds, killHitStopSeconds);
            if (lethal && stopSeconds > 0f) RequestHitStop(stopSeconds, ref lastKillStopAt, killHitStopMinInterval);
            else RequestHitStop(stopSeconds, ref lastHitStopAt, hitStopMinInterval);
            if (damage.Style == ImpactStyle.Heavy && heavyCameraShake && Time.time >= nextShakeAt)
            {
                if (shake == null) shake = FindFirstObjectByType<CameraShake>();
                if (shake != null) shake.Shake(ShakeLevel.Light);
                nextShakeAt = Time.time + shakeInterval;
            }
        }

        private void OnHpChanged(float current, float max)
        {
            var previous = lastHp;
            lastHp = current;
            if (!CanPlay || current >= previous || player.Form != PlayerForm.Body) return;
            var source = FindBodySprite(gameObject);
            if (source != null) FlashSprite(source, new Color(1f, 0.7f, 0.65f));
            var center = source != null ? (Vector2)source.bounds.center : (Vector2)transform.position;
            SpawnBurst(center, Vector2.up, new Color(1f, 0.4f, 0.28f), ImpactStyle.Pierce, false, source);
            SoulSfx.Play("player.hurt", soundVolume * 2f);
            // 붉은 화면 플래시는 육체가 처음 피해를 받을 때 만든다(적 쪽 연출 오브젝트와 시험에는 캔버스가 생기지 않는다).
            if (hurtFlash == null)
            {
                hurtFlash = GetComponent<PlayerHurtScreenFlash>();
                if (hurtFlash == null) hurtFlash = gameObject.AddComponent<PlayerHurtScreenFlash>();
            }

            hurtFlash.Flash();
            if (current > 0f) RequestHitStop(hurtHitStopSeconds, ref lastHurtStopAt, hurtHitStopMinInterval);
        }

        // 멈춤은 GameFlow.RequestHitStop이 맡아 ESC·능력 선택 같은 다른 정지를 덮지 않는다. 실제 시간 기준 최소 간격을 둔다.
        // 요청은 그 자리에서 멈추지 않고 같은 프레임의 LateUpdate에서 적용한다. 피해 처리 중에 timeScale이 0이 되면
        // HpChanged 뒤에 불리는 Damaged 후속 처리(가시 갑주 반사 등)가 PlayerPauseRule에 막혀 건너뛰기 때문이다.
        private void RequestHitStop(float seconds, ref float lastAt, float minInterval)
        {
            if (!hitStopEnabled || seconds <= 0f || flow == null || !flow.IsPlaying) return;
            if (Time.unscaledTime - lastAt < minInterval) return;
            lastAt = Time.unscaledTime;
            pendingHitStop = Mathf.Max(pendingHitStop, seconds);
        }

        private void ApplyPendingHitStop()
        {
            if (pendingHitStop <= 0f) return;
            var seconds = pendingHitStop;
            pendingHitStop = 0f;
            if (hitStopEnabled && flow != null) flow.RequestHitStop(seconds);
        }

        private void OnFormChanged(PlayerForm form)
        {
            lastHp = player.CurrentHp;
            foreach (var flash in flashes)
                if (flash.Source != null && flash.Source.transform.IsChildOf(transform)) flash.Remaining = 0f;
        }

        private bool IsVisible(Vector3 position)
        {
            if (view == null) view = Camera.main;
            if (view == null) return true;
            var point = view.WorldToViewportPoint(position);
            return point.z > 0 && point.x >= -0.05f && point.x <= 1.05f && point.y >= -0.05f && point.y <= 1.05f;
        }

        private static SpriteRenderer FindBodySprite(GameObject target)
        {
            var root = target.GetComponent<SpriteRenderer>();
            if (root != null && root.sprite != null && root.enabled) return root;
            var visual = target.transform.Find("Visual");
            if (visual != null)
            {
                var renderer = visual.GetComponent<SpriteRenderer>();
                if (renderer != null && renderer.sprite != null && renderer.enabled) return renderer;
            }
            return null;
        }

        private void FlashSprite(SpriteRenderer source, Color color)
        {
            if (silhouetteMaterial == null) return;
            Flash slot = null;
            foreach (var candidate in flashes)
                if (candidate.Source == source) { slot = candidate; break; }
            if (slot == null)
                foreach (var candidate in flashes)
                    if (candidate.Remaining <= 0f || candidate.Source == null) { slot = candidate; break; }
            if (slot == null && flashes.Count < maxBursts)
            {
                var overlay = new GameObject("ImpactFlash").AddComponent<SpriteRenderer>();
                overlay.transform.SetParent(effectsRoot.transform, false);
                overlay.sharedMaterial = silhouetteMaterial;
                slot = new Flash { Overlay = overlay };
                flashes.Add(slot);
            }
            if (slot == null) return;
            if (slot.Source == source && Time.time - slot.LastStartedAt < flashInterval) return;
            slot.Source = source;
            slot.LastStartedAt = Time.time;
            slot.Remaining = flashSeconds;
            slot.Color = color;
        }

        private Burst GetBurst()
        {
            foreach (var slot in bursts) if (!slot.Active) return slot;
            if (bursts.Count >= maxBursts) return null;
            var burst = new Burst { Root = new GameObject("ImpactBurst") };
            burst.Root.transform.SetParent(effectsRoot.transform, false);
            for (int i = 0; i < burst.Sparks.Length; i++)
            {
                var renderer = new GameObject("Spark").AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(burst.Root.transform, false);
                renderer.sprite = pixel;
                if (silhouetteMaterial != null) renderer.sharedMaterial = silhouetteMaterial;
                burst.Sparks[i] = renderer;
            }
            bursts.Add(burst);
            return burst;
        }

        private void SpawnBurst(Vector2 center, Vector2 direction, Color color, ImpactStyle style, bool lethal, SpriteRenderer source)
        {
            var burst = GetBurst();
            if (burst == null) return;
            burst.Active = true;
            burst.Age = 0f;
            burst.Duration = sparkSeconds * (lethal ? 1.4f : 1f);
            burst.Origin = center;
            burst.Color = color;
            burst.Size = style == ImpactStyle.Heavy ? 1.5f : style == ImpactStyle.Soul ? 0.7f : 1f;
            burst.Size *= sparkScale;
            if (lethal) burst.Size *= 1.3f;
            var angle = Mathf.Atan2(direction.y, direction.x);
            for (int i = 0; i < burst.Sparks.Length; i++)
            {
                float spread = style == ImpactStyle.Pierce ? 0.65f : 2.6f;
                float a = angle + (Next01() - 0.5f) * spread * 2f;
                burst.Velocity[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (2f + Next01() * 3f) * sparkTravel;
                var renderer = burst.Sparks[i];
                renderer.sortingLayerID = source != null ? source.sortingLayerID : 0;
                renderer.sortingOrder = (source != null ? source.sortingOrder : 0) + sparkSortingOffset;
                renderer.transform.rotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
            }
            burst.Root.SetActive(true);
            DrawBurst(burst);
        }

        private void DrawBurst(Burst burst)
        {
            var t = Mathf.Clamp01(burst.Age / burst.Duration);
            for (int i = 0; i < burst.Sparks.Length; i++)
            {
                var renderer = burst.Sparks[i];
                var position = burst.Origin + burst.Velocity[i].normalized * (0.12f * burst.Size)
                    + burst.Velocity[i] * burst.Duration * (1f - (1f - t) * (1f - t));
                position.x = Mathf.Round(position.x * 32f) / 32f;
                position.y = Mathf.Round(position.y * 32f) / 32f;
                renderer.transform.position = position;
                // 전반에는 색과 두께를 유지해 명중점을 읽을 수 있게 하고, 후반에만 사라진다.
                renderer.transform.localScale = new Vector3(
                    Mathf.Max(2f, (i == 0 ? 12f : 7f) * (1f - t * 0.65f) * burst.Size),
                    (t < 0.6f ? 3f : 2f) * burst.Size, 1f);
                var color = burst.Color;
                color.a = Mathf.Clamp01((1f - t) / 0.45f);
                renderer.color = color;
            }
        }

        private void LateUpdate()
        {
            if (!feedbackEnabled) { pendingHitStop = 0f; Clear(); return; }
            ApplyPendingHitStop();
            var dt = Time.deltaTime;
            ActiveBurstCount = 0;
            foreach (var burst in bursts)
            {
                if (!burst.Active) continue;
                burst.Age += dt;
                if (burst.Age >= burst.Duration)
                {
                    burst.Active = false;
                    burst.Root.SetActive(false);
                    continue;
                }
                ActiveBurstCount++;
                DrawBurst(burst);
            }
            foreach (var flash in flashes)
            {
                flash.Remaining -= dt;
                var source = flash.Source;
                var overlay = flash.Overlay;
                overlay.enabled = flash.Remaining > 0f && source != null && source.enabled && source.gameObject.activeInHierarchy;
                if (!overlay.enabled) continue;
                overlay.sprite = source.sprite;
                overlay.flipX = source.flipX;
                overlay.flipY = source.flipY;
                overlay.sortingLayerID = source.sortingLayerID;
                overlay.sortingOrder = source.sortingOrder + 1;
                overlay.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                overlay.transform.localScale = source.transform.lossyScale;
                var color = flash.Color;
                color.a = source.color.a * Mathf.Clamp01(flash.Remaining / flashSeconds) * flashOpacity;
                overlay.color = color;
            }
        }

        private void PlaySound(int index, float gain = 1f)
        {
            if (soundVolume <= 0f || Time.time < nextSoundAt) return;
            nextSoundAt = Time.time + soundInterval;
            var id = index == 5 ? "impact.finish" : "impact." + ((ImpactStyle)index).ToString().ToLowerInvariant();
            SoulSfx.Play(id, soundVolume * 2f * gain);
        }

        // 외부 음원 없이 생성하는 짧은 타격음. 공격별 음높이와 저음 비중을 나눈다.
        private float Next01()
        {
            randomState ^= randomState << 13;
            randomState ^= randomState >> 17;
            randomState ^= randomState << 5;
            return (randomState & 0xffffff) / 16777216f;
        }

        private static Color ColorFor(ImpactStyle style)
        {
            switch (style)
            {
                case ImpactStyle.Slash: return new Color(1f, 0.85f, 0.5f);
                case ImpactStyle.Pierce: return new Color(0.9f, 0.7f, 1f);
                case ImpactStyle.Heavy: return new Color(1f, 0.65f, 0.3f);
                case ImpactStyle.Soul: return new Color(0.35f, 1f, 0.9f);
                default: return new Color(0.5f, 0.8f, 1f);
            }
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play && next != GameState.Pause) Clear();
        }

        private void Clear()
        {
            foreach (var flash in flashes)
            {
                flash.Remaining = 0f;
                flash.LastStartedAt = float.NegativeInfinity;
                if (flash.Overlay != null) flash.Overlay.enabled = false;
            }
            foreach (var burst in bursts)
            {
                burst.Active = false;
                if (burst.Root != null) burst.Root.SetActive(false);
            }
            ActiveBurstCount = 0;
            AcceptedHitCount = 0;
            nextSoundAt = nextShakeAt = 0f;
        }

        private void OnDisable()
        {
            ImpactEvents.Accepted -= OnImpact;
            if (player != null) { player.HpChanged -= OnHpChanged; player.FormChanged -= OnFormChanged; }
            if (flow != null) { flow.StateChanged -= OnStateChanged; flow.RunResetRequested -= Clear; }
            flow = null;
            Clear();
        }

        private void OnDestroy()
        {
            if (effectsRoot != null) Destroy(effectsRoot);
            if (pixel != null) Destroy(pixel);
            if (pixelTexture != null) Destroy(pixelTexture);
        }
    }
}
