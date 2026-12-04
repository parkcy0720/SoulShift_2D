#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#686). 릴리스 빌드에는 컴파일되지 않는다.
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// 보스 탭의 "시간 종료 테스트" 버튼. 기존 보스 버튼을 런타임에 복제해 각 행 안에 붙인다(프리팹은 그대로).
    /// 누르면 창을 닫아 DeveloperTool 정지를 풀고 BossTimeOverJumpStrike.Begin을 부른다.
    /// 이미 필드에 나와 있는 보스만 대상이다(소환은 기존 "보스로 이동"이 한다).
    /// </summary>
    public sealed partial class DeveloperWindow
    {
        private readonly List<Button> timeOverButtons = new List<Button>();
        private readonly Dictionary<int, GameObject> spawnedBosses = new Dictionary<int, GameObject>();
        private BossDirector timeOverDirector;

        private void WireTimeOverButtons()
        {
            if (timeOverButtons.Count > 0) return;
            for (var i = 0; i < view.bossButtons.Length; i++)
            {
                var source = view.bossButtons[i];
                if (source == null) continue;

                var clone = Instantiate(source.gameObject, source.transform.parent);
                clone.name = $"TimeOverTest_{i}";
                foreach (Transform child in clone.transform)
                    if (child.name != "Label") Destroy(child.gameObject);

                var rect = (RectTransform)clone.transform;
                var origin = (RectTransform)source.transform;
                rect.anchorMin = origin.anchorMin;
                rect.anchorMax = origin.anchorMax;
                rect.pivot = origin.pivot;
                rect.sizeDelta = new Vector2(100f, 22f);
                rect.anchoredPosition = origin.anchoredPosition + new Vector2(112f, -5f);

                var label = clone.transform.Find("Label")?.GetComponent<Text>();
                if (label != null)
                {
                    label.text = "시간 종료 테스트";
                    label.alignment = TextAnchor.MiddleCenter;
                    label.rectTransform.offsetMin = Vector2.zero;
                }

                var button = clone.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                var index = i;
                button.onClick.AddListener(() => StartTimeOverTest(index));
                timeOverButtons.Add(button);
            }
        }

        private void TrackBossSpawns()
        {
            if (bossDirector == timeOverDirector) return;
            if (timeOverDirector != null) timeOverDirector.BossSpawned -= OnTimeOverBossSpawned;
            timeOverDirector = bossDirector;
            if (timeOverDirector != null) timeOverDirector.BossSpawned += OnTimeOverBossSpawned;
        }

        private void OnTimeOverBossSpawned(int index, GameObject boss) => spawnedBosses[index] = boss;

        private GameObject FindLiveBoss(int index)
        {
            if (!spawnedBosses.TryGetValue(index, out var boss) || boss == null) return null;
            var health = boss.GetComponent<EnemyHealth>();
            return health != null && health.IsAlive ? boss : null;
        }

        private BossTimeOverJumpStrike GetStrike()
        {
            var host = bossArrival != null ? bossArrival.gameObject : bossDirector != null ? bossDirector.gameObject : null;
            if (host == null) return null;
            var strike = host.GetComponent<BossTimeOverJumpStrike>();
            return strike != null ? strike : host.AddComponent<BossTimeOverJumpStrike>();
        }

        private string GetTimeOverBlockReason(int index, bool entrancePlaying)
        {
            var host = bossArrival != null ? bossArrival.gameObject : bossDirector != null ? bossDirector.gameObject : null;
            var running = host != null && host.TryGetComponent<BossTimeOverJumpStrike>(out var s) && s.IsRunning;
            return DeveloperWindowRules.GetTimeOverTestBlockReason(HasRunAndBosses(index),
                FindLiveBoss(index) != null, entrancePlaying, running);
        }

        /// <summary>창을 닫아 정지를 풀고 해당 보스로 시간 종료 점프 일격을 시작한다. 시작하면 true.</summary>
        public bool StartTimeOverTest(int index)
        {
            ResolveReferences();
            TrackBossSpawns();
            var reason = GetTimeOverBlockReason(index, IsBossEntrancePlaying());
            if (reason != null)
            {
                Debug.Log($"[DeveloperWindow] 시간 종료 테스트 불가: {reason}");
                RefreshBossPage();
                return false;
            }

            var boss = FindLiveBoss(index);
            var strike = GetStrike();
            Close();
            var started = strike != null && strike.Begin(boss, index);
            if (!started) Debug.LogWarning("[DeveloperWindow] 시간 종료 테스트를 시작하지 못했어요(다른 정지 사유나 PLAY 아님).");
            return started;
        }

        private void RefreshTimeOverButtons()
        {
            TrackBossSpawns();
            var entrancePlaying = IsBossEntrancePlaying();
            for (var i = 0; i < timeOverButtons.Count; i++)
                if (timeOverButtons[i] != null)
                    timeOverButtons[i].interactable = GetTimeOverBlockReason(i, entrancePlaying) == null;
        }
    }
}
#endif
