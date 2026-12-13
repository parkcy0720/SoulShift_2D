using System.Collections;
using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스 등장 충격파·먼지와 보스 처치 폭발을 재생한다(연출만). BossDirector.BossSpawned·BossKilled를 구독하고
    /// 스프라이트 재생은 BossSpriteFx를 재사용한다. 에셋이 없으면 아무것도 하지 않는다. 보스·씬·프리팹은 수정하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossFeelFx : MonoBehaviour
    {
        [SerializeField] private bool fxEnabled = true;
        [Tooltip("몸체·포탈 표시 시작부터 발밑 충격파·먼지까지의 지연(초, 시험값). 1초 등장 모션의 착지 구간에 맞춘다.")]
        [SerializeField, Range(0f, .5f)] private float entranceImpactDelaySeconds = .5f;

        private BossDirector director;
        private float nextSearchAt;

        public int EntranceCount { get; private set; }
        public int DefeatCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var state in FindObjectsByType<PlayerStateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (state.gameObject.scene == scene && state.GetComponent<BossFeelFx>() == null)
                    state.gameObject.AddComponent<BossFeelFx>();
        }

        private void OnDisable() { StopAllCoroutines(); Unbind(); }

        private void OnDestroy() => Unbind();

        private void Update()
        {
            if (director != null || Time.unscaledTime < nextSearchAt) return;
            nextSearchAt = Time.unscaledTime + 0.5f;
            var found = FindFirstObjectByType<BossDirector>();
            if (found != null) Bind(found);
        }

        public void Bind(BossDirector target)
        {
            Unbind();
            if (target == null) return;
            director = target;
            director.BossSpawned += OnBossSpawned;
            director.BossKilled += OnBossKilled;
        }

        private void Unbind()
        {
            StopAllCoroutines();
            if (director != null)
            {
                director.BossSpawned -= OnBossSpawned;
                director.BossKilled -= OnBossKilled;
            }
            director = null;
        }

        // 보스는 몸체 피벗이 발 위치라 transform.position에 발밑 링을 놓는다. 링은 몸 아래, 먼지는 링 위·몸 아래.
        private void OnBossSpawned(int index, GameObject boss)
        {
            if (!fxEnabled || boss == null) return;
            var entrance = boss.GetComponent<BossEntrance>();
            if (entrance != null && entrance.IsPlaying)
            {
                StartCoroutine(WaitForEntrance(boss, entrance));
                return;
            }
            PlayEntrance(boss);
        }

        private IEnumerator WaitForEntrance(GameObject boss, BossEntrance entrance)
        {
            while (boss != null && entrance != null && entrance.IsPlaying && !entrance.HasPresentationStarted)
                yield return null;
            var remaining = Mathf.Clamp(entranceImpactDelaySeconds, 0f, .5f);
            while (boss != null && entrance != null && entrance.IsPlaying && remaining > 0f)
            {
                yield return null;
                remaining -= Time.deltaTime;
            }
            if (fxEnabled && boss != null && entrance != null && entrance.IsPlaying && entrance.HasPresentationStarted)
                PlayEntrance(boss);
        }

        private void PlayEntrance(GameObject boss)
        {
            var body = boss.GetComponentInChildren<SpriteRenderer>();
            var layer = body != null ? body.sortingLayerID : 0;
            var order = body != null ? body.sortingOrder : 0;
            var ring = BossSpriteFx.Play(BossFeelFxSprites.Load(BossFeelFxSprites.EntranceShockwave), BossFeelFxSprites.ShockwaveFps,
                boss.transform.position, 1f, layer, order - 3, boss.scene);
            var dust = BossSpriteFx.Play(BossFeelFxSprites.Load(BossFeelFxSprites.EntranceDust), BossFeelFxSprites.DustFps,
                boss.transform.position, 1f, layer, order - 2, boss.scene);
            if (ring != null || dust != null) EntranceCount++;
        }

        // 보스는 이미 사라질 수 있어 그림 순서는 플레이어 몸체 기준으로 맨 위쪽에 둔다.
        private void OnBossKilled(int index, Vector2 position, bool isFinal)
        {
            if (!fxEnabled) return;
            var body = GetComponentInChildren<SpriteRenderer>();
            var layer = body != null ? body.sortingLayerID : 0;
            var order = body != null ? body.sortingOrder : 0;
            var burst = BossSpriteFx.Play(BossFeelFxSprites.Load(BossFeelFxSprites.BossDefeatBurst), BossFeelFxSprites.BossBurstFps,
                position, 1f, layer, order + 60, gameObject.scene);
            if (burst != null) DefeatCount++;
        }
    }
}
