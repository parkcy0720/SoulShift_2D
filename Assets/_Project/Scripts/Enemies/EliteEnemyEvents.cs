using System;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>엘리트 적의 종류(#678). 정의 ID(EnemyDefinition.Id)로 정한다. 네 종류 밖의 엘리트(예: 일반 잡몹)는 Other다.</summary>
    public enum EliteEnemyKind
    {
        Other = 0,
        Knight = 1,
        Mage = 2,
        Assassin = 3,
        Golem = 4
    }

    /// <summary>엘리트 사망 이벤트로 전달하는 값. 위치는 사망 순간의 월드 좌표(2D)다.</summary>
    public readonly struct EliteEnemyDeathInfo
    {
        public EliteEnemyDeathInfo(Vector2 position, EliteEnemyKind kind, string enemyId, bool isElite)
        {
            Position = position;
            Kind = kind;
            EnemyId = enemyId;
            IsElite = isElite;
        }

        public Vector2 Position { get; }
        public EliteEnemyKind Kind { get; }
        /// <summary>EnemyDefinition.Id 원문(예: enemy.warrior). 종류 열거형으로 구분되지 않는 개체를 식별할 때 쓴다.</summary>
        public string EnemyId { get; }
        /// <summary>엘리트이면 true. 이 이벤트는 엘리트 사망에만 발행되므로 항상 true다(받는 쪽이 값을 그대로 확인할 수 있게 둔다).</summary>
        public bool IsElite { get; }
    }

    /// <summary>
    /// 엘리트 적 사망 알림(#678 → C의 #679 코인 주머니 드롭). 엘리트 한 마리당 사망할 때 정확히 한 번 발행한다.
    /// 구독자가 없어도 오류가 없고, 한 구독자의 예외가 다른 구독자를 막지 않는다. 구독자는 OnDisable/OnDestroy에서 해제한다.
    /// </summary>
    public static class EliteEnemyEvents
    {
        public static event Action<EliteEnemyDeathInfo> Died;

        /// <summary>발행은 엘리트 사망을 감지하는 EliteSkillUser만 한다. 구독자의 예외는 로그로 남기고 나머지 구독자를 계속 부른다.</summary>
        public static void RaiseDied(EliteEnemyDeathInfo info)
        {
            var handlers = Died;
            if (handlers == null)
            {
                return;
            }

            foreach (Action<EliteEnemyDeathInfo> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(info);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Died = null;
    }

    /// <summary>엘리트 규칙(순수 함수·상수). 종류별 스킬 ID와 쿨타임 기본값.</summary>
    public static class EliteEnemyRules
    {
        /// <summary>
        /// 엘리트 스킬 쿨타임(초). A(#677)의 수치와 같은 값이어야 한다. A의 정의가 아직 없어 임시값(TBD)이며,
        /// A가 수치를 정의하면 EliteSkillUser의 Inspector 값이나 이 상수를 그쪽으로 맞춘다.
        /// </summary>
        public const float DefaultSkillCooldown = 2.5f;

        public const string KnightSkillId = "knight.sword_wave";      // 검기 파동
        public const string MageSkillId = "mage.wandering_embers";    // 떠도는 불씨
        public const string AssassinSkillId = "assassin.fan_daggers"; // 사방 비수
        public const string GolemSkillId = "golem.boulder_throw";     // 거석 투척

        /// <summary>정의 ID로 종류를 정한다. 모르는 ID·null은 Other.</summary>
        public static EliteEnemyKind KindOf(string enemyId)
        {
            switch (enemyId)
            {
                case "enemy.warrior": return EliteEnemyKind.Knight;
                case "enemy.mage": return EliteEnemyKind.Mage;
                case "enemy.assassin": return EliteEnemyKind.Assassin;
                case "enemy.golem": return EliteEnemyKind.Golem;
                default: return EliteEnemyKind.Other;
            }
        }

        /// <summary>종류가 쓰는 스킬 정의 ID. 스킬이 없는 종류(Other)는 null.</summary>
        public static string SkillIdOf(EliteEnemyKind kind)
        {
            switch (kind)
            {
                case EliteEnemyKind.Knight: return KnightSkillId;
                case EliteEnemyKind.Mage: return MageSkillId;
                case EliteEnemyKind.Assassin: return AssassinSkillId;
                case EliteEnemyKind.Golem: return GolemSkillId;
                default: return null;
            }
        }

        /// <summary>유효한 쿨타임(유한한 양수)인지.</summary>
        public static bool IsValidCooldown(float seconds) => seconds > 0f && !float.IsNaN(seconds) && !float.IsInfinity(seconds);
    }
}
