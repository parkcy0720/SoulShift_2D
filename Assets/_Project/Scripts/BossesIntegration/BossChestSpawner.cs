using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 중간 보스(Boss_Mid1·Mid2) 처치 위치에 상자를 하나 만든다(#421). 최종 보스는 만들지 않는다.
    /// BossDirector.BossKilled(번호, 위치, 최종 여부)를 구독하고, 같은 런에서 같은 번호의 상자는 한 번만 만든다.
    /// 상자는 열 때까지(다음 보스 등장 뒤에도) 남고, GameFlow.RunResetRequested(새 판)에서 모두 지운다.
    /// 즉시 코인·HP 지급(구 BossRewardGranter)은 폐지됐다. 씬 수정 없이 BossDirector마다 자동으로 하나 만들어진다.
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

            rewardSpawner = explicitRewardSpawner ?? rewardSpawner ?? new DropSystemBossChestRewardSpawner(settings);

            var go = new GameObject($"BossChest_{spawnIndex}");
            go.transform.position = position;
            go.transform.localScale = new Vector3(0.9f, 0.7f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = PlaceholderSprite();
            renderer.color = new Color(0.85f, 0.62f, 0.15f);
            renderer.sortingOrder = 5;

            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = Vector2.one;

            var chest = go.AddComponent<BossChest>();
            chest.Initialize(spawnIndex, tier, rewardSpawner);
            chest.Opened += (c, info) => { if (renderer != null) renderer.color = new Color(0.45f, 0.35f, 0.15f); };
            chests.Add(chest);
            ChestCreated?.Invoke(chest);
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
