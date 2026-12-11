using System;
using System.Collections.Generic;

namespace SoulShift.Player.Monologue
{
    public enum SoulMonologueCue
    {
        ForestEnter, FirstPossession, BossWarning, LavaEnter, LavaHurt, PlatformEnter,
        PlatformTriggered, FearSlow, RuinsEnter, RuinsHurt, Wave, Elite, SoulEnter,
        SoulFinal, LowHp, LowCollapse, StackMilestone, SkillMax, Shop, SoulLow,
        // AD4-19(#701): 상황별 30초 쿨다운·표시 중 새 대사 무시 정책을 쓰는 대사
        SkillLost, BossBodyLava, BossBodyPlatform, BossBodyFear, BossBodyRuins,
        // #790: 상황별 대사 추가(보스 처치·상자 개봉·스킬 레벨업·다시 빙의). 모두 표시 중인 대사를 끊지 않는다.
        BossDefeated, ChestOpened, SkillLevelUp, Repossession,
        // #790 후속: 어떤 상황에서 어떤 몸이 유리한지 알려 주는 상황 판정 대사(포위·원거리 위협·근접 적 접근). 판정은 SoulMonologueSituationScanner.
        Surrounded, RangedThreat, MeleeApproach,
        // 포위 + 체력 50% 이하 + 현재 몸이 골렘이 아닐 때 포위 대사 대신 나오는 대사(쿨다운은 포위와 같은 슬롯을 쓴다).
        SurroundedLowHp
    }

    public static class SoulMonologueCatalog
    {
        public static string Text(SoulMonologueCue cue)
        {
            switch (cue)
            {
                case SoulMonologueCue.ForestEnter: return "여기서 멈출 수는 없어...몸이 필요해...!";
                case SoulMonologueCue.FirstPossession: return "살았다!! 그런데...점점 무너지는 것 같아...";
                case SoulMonologueCue.BossWarning: return "땅이 흔들려… 뭔가 올라오고 있어.";
                case SoulMonologueCue.LavaEnter: return "용암이 너무 뜨거워 보여…! 발밑을 조심해야겠어.";
                case SoulMonologueCue.LavaHurt: return "아야! 너무 뜨거워… 돌로 된 몸이라면 괜찮을까?";
                case SoulMonologueCue.PlatformEnter: return "수상한 발판이 깔려 있어… 조심해서 움직이자.";
                case SoulMonologueCue.PlatformTriggered: return "앗, 저 녀석이 빨라졌어! 예리한 몸이라면 가볍게 지나갈 수 있을까?";
                case SoulMonologueCue.FearSlow: return "너무 무서워서 못 걷겠어… 굳센 갑옷에 기대면 이 공포를 버틸 수 있을까?";
                case SoulMonologueCue.RuinsEnter: return "바닥의 문양에서 마력이 느껴져… 가까이 가도 괜찮을까?";
                case SoulMonologueCue.RuinsHurt: return "으앗, 문양이 터졌어! 마력을 다루는 몸이라면 괜찮을지도…";
                case SoulMonologueCue.Wave: return "기척이 한꺼번에 몰려와…! 빠져나갈 길부터 찾아야겠어.";
                case SoulMonologueCue.Elite: return "저 녀석… 다른 녀석들보다 기척이 강해. 조심해야겠어.";
                case SoulMonologueCue.SoulEnter: return "30초 안에 다른 몸을 찾아야 해. 서두르자!";
                case SoulMonologueCue.SoulFinal: return "영혼이 더 빨리 흩어지고 있어… 서둘러 다른 몸을 찾아야 해!";
                case SoulMonologueCue.LowHp: return "이 몸이 곧 끝날 것 같아… 다른 몸을 찾아야겠어.";
                case SoulMonologueCue.LowCollapse: return "몸이 무너지고 있어… 더 버티기 전에 옮겨야겠어.";
                case SoulMonologueCue.SoulLow: return "영혼이 점점 흩어지고 있어… 더 늦기 전에 몸을 찾아야 해!";
                case SoulMonologueCue.StackMilestone:
                case SoulMonologueCue.SkillMax: return "강해진 기분이야!";
                case SoulMonologueCue.SkillLost: return "으윽...몸이 붕괴해버렸다...스킬도 사라진 것 같아...";
                case SoulMonologueCue.BossBodyLava: return "이 몸이라면 뜨겁지않아!";
                case SoulMonologueCue.BossBodyPlatform: return "이 몸이라면 발판도 나를 눈치채지 못할 거야…";
                case SoulMonologueCue.BossBodyFear: return "이 몸이라면...두렵지않아!";
                case SoulMonologueCue.BossBodyRuins: return "이 몸이라면 문양의 마력도 버틸 수 있어…";
                case SoulMonologueCue.BossDefeated: return "해냈어…! 하지만 아직 끝이 아닐 거야.";
                case SoulMonologueCue.ChestOpened: return "상자 안의 것을 챙겼어. 이걸로 조금은 더 버틸 수 있겠지.";
                case SoulMonologueCue.SkillLevelUp: return "힘이 한층 더 강해졌어!";
                case SoulMonologueCue.Repossession: return "또 하나의 몸을 얻었어. 이번엔 더 오래 버텨 보자.";
                case SoulMonologueCue.Surrounded: return "사방이 적이야… 한꺼번에 쓸어낼 수 있는 몸이 있으면 좋을 텐데.";
                case SoulMonologueCue.RangedThreat: return "저 뒤에서 쏘는 놈이 거슬려… 빠르게 돌아 들어갈 수 있는 몸이라면.";
                case SoulMonologueCue.MeleeApproach: return "저것들이 다가오고 있어… 닿기 전에 멀리서 처치할 수 있는 몸이라면.";
                case SoulMonologueCue.SurroundedLowHp: return "이대로는 오래 못 버텨… 공격을 견딜 단단한 몸이 있다면.";
                case SoulMonologueCue.Shop: return "어느새 돈이 많이 모였네! 상점에서 쓸 만한 걸 찾아볼까?";
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }

        /// <summary>AD-Q61: 상황별 쿨다운을 쓰는 대사. 다른 대사가 표시 중이면 버리지 않고 짧게 기다렸다가 나온다(묻힘 방지). 감찰관 발판(PlatformTriggered)도 포함한다.</summary>
        public static bool UsesSituationPolicy(SoulMonologueCue cue)
        {
            switch (cue)
            {
                case SoulMonologueCue.SkillLost:
                case SoulMonologueCue.PlatformTriggered:
                case SoulMonologueCue.BossDefeated:
                case SoulMonologueCue.ChestOpened:
                case SoulMonologueCue.SkillLevelUp:
                case SoulMonologueCue.Surrounded:
                case SoulMonologueCue.SurroundedLowHp:
                case SoulMonologueCue.RangedThreat:
                case SoulMonologueCue.MeleeApproach:
                case SoulMonologueCue.BossBodyLava:
                case SoulMonologueCue.BossBodyPlatform:
                case SoulMonologueCue.BossBodyFear:
                case SoulMonologueCue.BossBodyRuins: return true;
                default: return false;
            }
        }

        /// <summary>보스 맵에서 지금 벌어지는 일을 알리는 대사. 표시 중인 대사가 있어도 끊고 바로 나온다(2026-12-10).</summary>
        public static bool IsBossMapLine(SoulMonologueCue cue)
        {
            switch (cue)
            {
                case SoulMonologueCue.LavaEnter:
                case SoulMonologueCue.LavaHurt:
                case SoulMonologueCue.PlatformEnter:
                case SoulMonologueCue.PlatformTriggered:
                case SoulMonologueCue.FearSlow:
                case SoulMonologueCue.RuinsEnter:
                case SoulMonologueCue.RuinsHurt:
                case SoulMonologueCue.BossBodyLava:
                case SoulMonologueCue.BossBodyPlatform:
                case SoulMonologueCue.BossBodyFear:
                case SoulMonologueCue.BossBodyRuins: return true;
                default: return false;
            }
        }

        public static int Priority(SoulMonologueCue cue)
        {
            switch (cue)
            {
                case SoulMonologueCue.BossWarning: return 120;
                // #790: 힌트(50)보다 낮고 일반 대사(20)보다 높다. 보스 처치는 그중 가장 먼저 나온다. 80 미만이라 표시 중인 대사를 끊지 않는다.
                case SoulMonologueCue.BossDefeated: return 60;
                case SoulMonologueCue.ChestOpened:
                case SoulMonologueCue.SkillLevelUp:
                case SoulMonologueCue.Repossession:
                case SoulMonologueCue.Surrounded:
                case SoulMonologueCue.SurroundedLowHp:
                case SoulMonologueCue.RangedThreat:
                case SoulMonologueCue.MeleeApproach: return 30;
                case SoulMonologueCue.SoulEnter:
                case SoulMonologueCue.SoulFinal: return 100;
                case SoulMonologueCue.LowHp:
                case SoulMonologueCue.LowCollapse:
                case SoulMonologueCue.SoulLow: return 80;
                default: return IsHint(cue) ? HintPriority : 20;
            }
        }

        /// <summary>상황 힌트 대사의 우선순위. 웨이브·상점·맵 진입 같은 일반 대사(20)보다 먼저 나오고, 위험 경고(80)처럼 표시 중인 대사를 끊지는 않는다.</summary>
        public const int HintPriority = 50;

        /// <summary>어떻게 대처할지 알려 주는 힌트 대사(맵 효과·맞는 몸 빙의·스킬 상실). 일반 대사에 묻히지 않게 우선한다.</summary>
        public static bool IsHint(SoulMonologueCue cue)
        {
            switch (cue)
            {
                case SoulMonologueCue.LavaEnter:
                case SoulMonologueCue.LavaHurt:
                case SoulMonologueCue.PlatformEnter:
                case SoulMonologueCue.PlatformTriggered:
                case SoulMonologueCue.FearSlow:
                case SoulMonologueCue.RuinsEnter:
                case SoulMonologueCue.RuinsHurt:
                case SoulMonologueCue.SkillLost:
                case SoulMonologueCue.BossBodyLava:
                case SoulMonologueCue.BossBodyPlatform:
                case SoulMonologueCue.BossBodyFear:
                case SoulMonologueCue.BossBodyRuins: return true;
                default: return false;
            }
        }
    }

    /// <summary>실제 사건 재발생 시만 요청한다. 간격 안의 요청을 나중에 자동 재생하지 않는다.</summary>
    public sealed class SoulMonologueQueue
    {
        private sealed class Entry
        {
            public string Key, Text;
            public int Priority;
            public float Age;
            public bool Persistent;
            public bool Interrupt;
            public float MaxWait;          // 0이면 Tick의 기본 대기 상한을 쓴다.
            public bool HadPrevious;       // 요청 직전의 쿨다운 기록. 한 번도 못 보여주고 사라지면 되돌린다.
            public float PreviousLast;
        }
        private readonly List<Entry> pending = new List<Entry>();
        private readonly HashSet<string> once = new HashSet<string>();
        private readonly Dictionary<string, float> last = new Dictionary<string, float>();
        private readonly Dictionary<string, bool> conditions = new Dictionary<string, bool>();
        private Entry current;
        private float time;
        public string CurrentKey => current?.Key;
        public string CurrentText => current?.Text;
        public float Remaining { get; private set; }
        public int PendingCount => pending.Count;

        /// <summary>큐가 센 누적 시간(초, Tick 합. 입력 잠금 중에는 흐르지 않고 Reset에서 0). 다른 규칙이 "마지막 표시 시각"을 같은 시계로 비교하는 데 쓴다.</summary>
        public float Now => time;

        /// <summary>지금 화면에 대사가 표시 중인지.</summary>
        public bool IsShowing => current != null;

        public bool Contains(string key) => current?.Key == key || pending.Exists(e => e.Key == key);

        /// <summary>대사가 대기열에서 나와 실제로 화면에 올라가는 순간(요청 시점이 아니라 표시 시점)에 불린다. 인자는 대사 키.</summary>
        public event Action<string> Shown;

        /// <summary>지금 이 키를 요청해도 거절되는지: 이미 표시·대기 중이거나, 마지막 요청 뒤 gap초가 지나지 않았다(Request의 앞 두 검사와 같은 기준).</summary>
        public bool IsBlocked(string key, float gap) =>
            Contains(key) || (last.TryGetValue(key, out var previous) && time - previous < Math.Max(0f, gap));

        public bool Rising(string key, bool active)
        {
            conditions.TryGetValue(key, out var previous);
            conditions[key] = active;
            return active && !previous;
        }

        /// <param name="maxWait">대기열에서 기다릴 최대 초. 0이면 Tick의 기본 상한. 넘기면 못 보여준 채 사라지고 쿨다운은 되돌린다.</param>
        public bool Request(string key, string text, int priority, float gap, bool oncePerRun = false, float maxWait = 0f, bool interrupt = false)
        {
            if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text) || once.Contains(key)) return false;
            if (current?.Key == key || pending.Exists(e => e.Key == key)) return false;
            if (last.TryGetValue(key, out var previous) && time - previous < Math.Max(0f, gap)) return false;
            if (current?.Text == text || pending.Exists(e => e.Text == text))
            {
                last[key] = time;
                if (oncePerRun) once.Add(key);
                return false;
            }
            if (pending.Count >= 12) return false;
            var hadPrevious = last.TryGetValue(key, out var before);
            last[key] = time;
            if (oncePerRun) once.Add(key);
            if (current != null && (interrupt || (priority >= 80 && priority > current.Priority))) { current = null; Remaining = 0f; }
            pending.Add(new Entry
            {
                Key = key, Text = text, Priority = priority, Persistent = oncePerRun, Interrupt = interrupt,
                MaxWait = Math.Max(0f, maxWait), HadPrevious = hadPrevious, PreviousLast = before
            });
            return true;
        }

        // 한 번도 화면에 나오지 못하고 사라진 대사는 쿨다운을 쓰지 않은 것으로 되돌린다(다음 기회에 다시 말할 수 있게).
        private void RestoreCooldown(Entry e)
        {
            if (e.Persistent) return;
            if (e.HadPrevious) last[e.Key] = e.PreviousLast; else last.Remove(e.Key);
        }

        public void Tick(float seconds, float duration, float maxQueuedAge)
        {
            seconds = Math.Max(0f, seconds);
            time += seconds;
            foreach (var item in pending) item.Age += seconds;
            var defaultWait = Math.Max(duration, maxQueuedAge);
            pending.RemoveAll(e =>
            {
                if (e.Persistent || e.Age <= (e.MaxWait > 0f ? e.MaxWait : defaultWait)) return false;
                RestoreCooldown(e);
                return true;
            });
            if (current != null)
            {
                Remaining = Math.Max(0f, Remaining - seconds);
                if (Remaining <= 0f) current = null;
            }
            if (current != null || pending.Count == 0) return;
            var best = 0;
            for (var i = 1; i < pending.Count; i++)
            {
                // 끊고 들어온 대사가 먼저이고, 여럿이면 가장 최근 것이 지금 상황에 맞는다.
                var item = pending[i];
                if (item.Interrupt || (!pending[best].Interrupt && item.Priority > pending[best].Priority)) best = i;
            }
            current = pending[best];
            pending.RemoveAt(best);
            Remaining = Math.Max(.1f, duration);
            Shown?.Invoke(current.Key);
        }

        public void Cancel(string key)
        {
            pending.RemoveAll(e =>
            {
                if (e.Key != key) return false;
                RestoreCooldown(e);
                return true;
            });
            if (current?.Key == key) { current = null; Remaining = 0f; }
        }
        /// <summary>대사 기능을 끌 때: 표시 중·대기 중 대사만 비운다(쿨다운·한 번만 기록은 유지).</summary>
        public void Flush() { pending.Clear(); current = null; Remaining = 0f; }
        public void Reset()
        {
            pending.Clear(); once.Clear(); last.Clear(); conditions.Clear(); current = null; Remaining = 0f; time = 0f;
        }
    }
}
