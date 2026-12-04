using System.Collections.Generic;
using SoulShift.ChestWiring;
using SoulShift.Core;
using SoulShift.EnvironmentAttacks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 중간 보스(Boss_Mid1·Mid2) 처치 위치에 상자를 하나 만든다(#421). 최종 보스는 만들지 않는다.
    /// BossDirector.BossKilled(번호, 위치, 최종 여부)를 구독하고, 같은 런에서 같은 번호의 상자는 한 번만 만든다.
    /// 상자는 열 때까지(다음 보스 등장 뒤에도) 남고, GameFlow.RunResetRequested(새 판)에서 모두 지운다.
    /// 보상은 코인·HP를 플레이어에게 바로 넣는다(#627, ImmediateBossChestRewardSpawner). 바닥에는 아무것도 떨어뜨리지 않는다.
    /// #690: 환경 공격·코인·체력 물약 3종을 확인 한 번으로 모두 지급한다. 화면(D)이 BossChest.RewardOffered를 구독하면 확인(Confirm) 때 지급하고,
    /// 화면이 하나도 없으면 열자마자 자동 수령한다(BossChestSettings.AutoClaimWithoutScreen). 기존 선택 화면(SelectionRequested 구독)이 있으면 D 화면이 올라올 때까지 그 흐름을 그대로 둔다.
    /// 처치 즉시 지급(구 BossRewardGranter)은 폐지된 상태 그대로다. 씬 수정 없이 BossDirector마다 자동으로 하나 만들어진다.
    /// 처치 위치 상자의 시각은 임시(단색 사각형)이며 아트는 별도 이슈 몫이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChestSpawner : MonoBehaviour
    {
        private const string SettingsResource = "BossChestSettings";

        [SerializeField] private BossDirector director;
        [SerializeField] private BossChestSettings settings;

        private readonly List<BossChest> chests = new List<BossChest>();
        private readonly HashSet<int> created = new HashSet<int>();
        private BossDirector subscribedDirector;
        private GameFlow subscribedFlow;
        private IBossChestRewardSpawner rewardSpawner;
        private IBossChestRewardSpawner explicitRewardSpawner;
        private IBossChestEnvironmentGrant explicitEnvironmentGrant;
        private IBossChestEnvironmentGrant environmentGrant;
        private Sprite placeholderSprite;

        /// <summary>지금 남아 있는(안 지워진) 상자.</summary>
        public IReadOnlyList<BossChest> Chests
        {
            get { chests.RemoveAll(c => c == null); return chests; }
        }

        /// <summary>상자가 만들어질 때마다 발행된다. 선택창(D)이 상자별 이벤트를 붙일 때 쓴다.</summary>
        public event System.Action<BossChest> ChestCreated;

        public void Configure(BossDirector bossDirector, BossChestSettings chestSettings, IBossChestRewardSpawner spawner)
        {
            Unsubscribe();
            director = bossDirector;
            settings = chestSettings;
            explicitRewardSpawner = spawner;
            rewardSpawner = null;
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>환경 공격 지급 접점을 바꾼다(C #691). 이후 만들어지는 상자부터 쓴다. null이면 기본 구현(ShopBossChestEnvironmentGrant).</summary>
        public void SetEnvironmentGrant(IBossChestEnvironmentGrant grant)
        {
            explicitEnvironmentGrant = grant;
            environmentGrant = null;
        }

        private void OnEnable() => Subscribe();
        private void Start() => Subscribe(); // GameFlow가 더 늦게 Awake된 Scene 대응
        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            if (director == null) director = FindFirstObjectByType<BossDirector>();
            if (director != null && subscribedDirector != director)
            {
                if (subscribedDirector != null) subscribedDirector.BossKilled -= OnBossKilled;
                subscribedDirector = director;
                subscribedDirector.BossKilled += OnBossKilled;
            }

            var flow = GameFlow.Instance;
            if (flow != null && flow != subscribedFlow)
            {
                if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = flow;
                subscribedFlow.RunResetRequested += OnRunResetRequested;
            }
        }

        private void Unsubscribe()
        {
            if (subscribedDirector != null) subscribedDirector.BossKilled -= OnBossKilled;
            subscribedDirector = null;
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = null;
        }

        private void OnRunResetRequested() => ClearChests();

        /// <summary>남은 상자를 모두 지우고 생성 기록도 비운다(새 판).</summary>
        public void ClearChests()
        {
            foreach (var chest in chests)
            {
                if (chest != null) Destroy(chest.gameObject);
            }

            chests.Clear();
            created.Clear();
        }

        private void OnBossKilled(int spawnIndex, Vector2 position, bool isFinal)
        {
            if (settings == null) settings = Resources.Load<BossChestSettings>(SettingsResource);
            if (settings == null)
            {
                Debug.LogWarning("[BossChestSpawner] Resources/BossChestSettings가 없어 기본 사양(드롭 정의 없음)을 씁니다.", this);
                settings = BossChestSettings.CreateDefault();
            }

            if (!BossChestRules.TryGetTier(settings.Tiers, spawnIndex, isFinal, out var tier)) return;
            if (!created.Add(spawnIndex)) return;

            rewardSpawner = explicitRewardSpawner ?? rewardSpawner ?? new ImmediateBossChestRewardSpawner();

            var go = new GameObject($"BossChest_{spawnIndex}");
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.9f, 0.7f, 1f);

            var openFrames = LoadOpenFrames();
            SpriteRenderer renderer;
            if (openFrames != null)
            {
                // 상자 에셋(#431): 판정 크기는 바깥 오브젝트(0.9x0.7)가 그대로 정하고, 그림은 자식에 둬 같은 크기로 보이게 한다.
                // 시트 프레임은 2유닛이라 가로 ChestVisualWidth 유닛으로 줄이고, 부모의 비균등 스케일은 되돌려 찌그러지지 않게 한다.
                var visual = new GameObject("ChestVisual");
                visual.transform.SetParent(go.transform, false);
                var fit = ChestVisualWidth / openFrames[0].bounds.size.x;
                visual.transform.localScale = new Vector3(fit / go.transform.localScale.x, fit / go.transform.localScale.y, 1f);
                renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = openFrames[0];
                renderer.sortingOrder = ChestSortingOrder;
            }
            else
            {
                renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = PlaceholderSprite();
                renderer.color = new Color(0.85f, 0.62f, 0.15f);
                renderer.sortingOrder = ChestSortingOrder;
            }

            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = Vector2.one;

            var chest = go.AddComponent<BossChest>();
            chest.Initialize(spawnIndex, tier, rewardSpawner);
            environmentGrant = explicitEnvironmentGrant ?? environmentGrant ?? new ShopBossChestEnvironmentGrant();
            var environmentId = BossChestRules.PickEnvironmentAttackId(settings.EnvironmentPolicy, spawnIndex, settings.FixedEnvironmentAttack,
                System.Enum.GetValues(typeof(EnvironmentAttackKind)).Length);
            chest.ConfigureRewardFlow(environmentGrant, environmentId, settings.AutoClaimWithoutScreen);
            // 눈에 띄도록 열 수 있는 동안만 금빛 빛무리를 켠다. 그림(ChestVisual) 뒤에 만들어져 외곽선 대상은 항상 그림이다.
            go.AddComponent<BossChestGlow>();
            chest.Opened += (c, info) =>
            {
                if (renderer == null) return;
                if (openFrames != null) StartCoroutine(PlayOpen(renderer, openFrames));
                else renderer.color = new Color(0.45f, 0.35f, 0.15f);
            };
            // 선택이 끝난 상자는 열린 그림이 맵에 남지 않게 서서히 지운다.
            chest.Consumed += c => { if (c != null) c.StartCoroutine(FadeAndDestroy(c, renderer)); };
            chests.Add(chest);
            ChestCreated?.Invoke(chest);
        }

        // 상자 열림 에셋(#431): Resources/boss_chest_open(6프레임, 00=닫힘 … 05=열림). 없으면 단색 사각형을 쓴다.
        public const string OpenSheet = "boss_chest_open";
        private const float OpenFps = 11f;
        // 시트 프레임 원본 크기(2유닛). 1.1일 때 너무 작아 보여 원본 크기로 키웠다(2026-11-21).
        private const float ChestVisualWidth = 2f;

        // 상자는 바닥 장식처럼 캐릭터(플레이어·적 order 0) 아래에 그린다. 겹치면 캐릭터가 위로 보인다(2026-11-22).
        // 빛무리·빛줄기(-4)와 외곽선(-3)은 상자 그림 뒤, 별가루(-1)는 상자 위이되 캐릭터 아래다. 바닥 타일(-100대)보다는 위다.
        public const int ChestSortingOrder = -2;

        private static Sprite[] LoadOpenFrames()
        {
            var frames = Resources.LoadAll<Sprite>(OpenSheet);
            if (frames.Length == 0) return null;

            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        // 열리는 순간 프레임을 한 번 재생하고 마지막(열린) 프레임에서 멈춘다. 일시정지 중에는 scaled 시간이라 멈춘다.
        private static System.Collections.IEnumerator PlayOpen(SpriteRenderer renderer, Sprite[] frames)
        {
            for (var i = 1; i < frames.Length; i++)
            {
                yield return new WaitForSeconds(1f / OpenFps);
                if (renderer == null) yield break;
                renderer.sprite = frames[i];
            }
        }

        // 소비된 상자를 ConsumedFadeSeconds 동안 투명하게 만든 뒤 지운다. 코루틴은 상자 자신에게 걸어 스포너가 꺼져도 끝까지 간다.
        private const float ConsumedFadeSeconds = 0.6f;

        private static System.Collections.IEnumerator FadeAndDestroy(BossChest chest, SpriteRenderer renderer)
        {
            var baseColor = renderer != null ? renderer.color : Color.white;
            for (var t = 0f; t < ConsumedFadeSeconds; t += Time.deltaTime)
            {
                if (renderer != null)
                {
                    baseColor.a = 1f - t / ConsumedFadeSeconds;
                    renderer.color = baseColor;
                }

                yield return null;
            }

            if (chest != null) Destroy(chest.gameObject);
        }

        private Sprite PlaceholderSprite()
        {
            if (placeholderSprite != null) return placeholderSprite;
            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = "BossChestPlaceholder" };
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            placeholderSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            return placeholderSprite;
        }

        // ---- 씬 수정 없는 자동 연결 ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            EnsureForScene();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureForScene();

        /// <summary>BossDirector마다 이 컴포넌트가 하나씩 있게 한다(없을 때만 만든다).</summary>
        public static void EnsureForScene()
        {
            var directors = FindObjectsByType<BossDirector>(FindObjectsSortMode.None);
            if (directors.Length == 0) return;

            var existing = FindObjectsByType<BossChestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var found in directors)
            {
                var has = false;
                foreach (var spawner in existing)
                {
                    if (spawner.director == found || spawner.subscribedDirector == found) { has = true; break; }
                }

                if (has) continue;

                var go = new GameObject("BossChestSpawner");
                go.SetActive(false);
                go.AddComponent<BossChestSpawner>().director = found;
                go.SetActive(true);
            }
        }
    }
}
