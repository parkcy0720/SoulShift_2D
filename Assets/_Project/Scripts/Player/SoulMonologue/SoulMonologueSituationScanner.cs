using System.Collections.Generic;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Mobs;
using SoulShift.Player.Monologue;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 포위·원거리 위협·근접 적 접근을 읽기 전용으로 판정해 혼잣말 큐 하나를 내보낸다(#790 후속, 안내·QA용).
    /// 적의 상태·AI·전투 코드는 읽기만 하고 바꾸지 않는다. 적 역할은 이미 공개된 정보만 쓴다:
    /// 원거리 = EnemyRangedAttackAdapter(적의 공격 요청을 투사체로 바꾸는 컴포넌트)를 가진 적, 근접 = 그 외 EnemyLifecycle2D 적.
    /// 표시 이름·외형·id로 판정하지 않는다(보스 제외만 기존 MobHealthBar.IsBossId를 쓴다).
    /// 한 번에 하나만 낸다: 포위 &gt; 원거리 위협 &gt; 근접 접근. 낸 상황의 유지 시간만 다시 센다(나머지는 유지).
    /// </summary>
    public sealed class SoulMonologueSituationScanner
    {
        private static readonly ContactFilter2D AnyCollider = CreateFilter();
        private static Collider2D[] buffer = new Collider2D[128];
        private readonly SoulMonologueSituationSettings settings;
        private readonly HashSet<int> seen = new HashSet<int>();
        private Dictionary<int, Vector2> previousPositions = new Dictionary<int, Vector2>();
        private Dictionary<int, Vector2> currentPositions = new Dictionary<int, Vector2>();
        private float scanTimer, meleeSampleTimer;
        private float surroundHeld, rangedHeld, meleeHeld;

        public SoulMonologueSituationScanner(SoulMonologueSituationSettings value) => settings = value ?? new SoulMonologueSituationSettings();

        // 마지막 검색 결과(시험·진단용)
        public int LastSurroundEnemies { get; private set; }
        public int LastSurroundSectors { get; private set; }
        public int LastRangedThreats { get; private set; }
        public int LastMeleeApproachers { get; private set; }

        private static ContactFilter2D CreateFilter()
        {
            var filter = new ContactFilter2D();
            filter.NoFilter(); // 트리거 충돌체도 포함. 적 판별은 충돌체가 아니라 EnemyLifecycle2D로 한다.
            return filter;
        }

        /// <summary>유지 시간·이전 거리 기록·검색 타이머를 모두 지운다(새 런·영혼 상태·일시정지·보스 연출).</summary>
        public void Reset()
        {
            scanTimer = meleeSampleTimer = 0f;
            surroundHeld = rangedHeld = meleeHeld = 0f;
            previousPositions.Clear(); currentPositions.Clear();
            LastSurroundEnemies = LastSurroundSectors = LastRangedThreats = LastMeleeApproachers = 0;
        }

        /// <param name="allowed">판정할 상황. 허용하지 않은 상황은 세지 않고 유지 시간도 쌓지 않는다.</param>
        public bool TryUpdate(float deltaTime, Vector2 player, SoulMonologueSituationMask allowed, out SoulMonologueCue cue)
        {
            cue = default;
            scanTimer += Mathf.Max(0f, deltaTime);
            if (scanTimer < settings.scanInterval) return false;
            var elapsed = scanTimer; scanTimer = 0f;
            Scan(elapsed, player, allowed);
            // 선택된 상황의 유지 시간만 지운다. 다른 상황이 쌓아 둔 유지 시간은 남겨, 쿨다운 등으로 선택이 반복돼도 굶지 않게 한다(#800 3차 리뷰).
            if ((allowed & SoulMonologueSituationMask.Surrounded) != 0 && surroundHeld >= settings.surroundSustain && surroundHeld > 0f) { cue = SoulMonologueCue.Surrounded; surroundHeld = 0f; }
            else if ((allowed & SoulMonologueSituationMask.RangedThreat) != 0 && rangedHeld >= settings.rangedSustain && rangedHeld > 0f) { cue = SoulMonologueCue.RangedThreat; rangedHeld = 0f; }
            else if ((allowed & SoulMonologueSituationMask.MeleeApproach) != 0 && meleeHeld >= settings.meleeSustain && meleeHeld > 0f) { cue = SoulMonologueCue.MeleeApproach; meleeHeld = 0f; }
            else return false;
            return true;
        }

        private void Scan(float elapsed, Vector2 player, SoulMonologueSituationMask allowed)
        {
            var radius = Mathf.Max(settings.surroundRadius, Mathf.Max(settings.rangedRadius, settings.meleeRadius));
            var size = Mathf.Clamp(settings.colliderBuffer, 16, 256);
            if (buffer.Length < size) buffer = new Collider2D[size];
            var count = Physics2D.OverlapCircle(player, radius, AnyCollider, buffer);

            var sampleMelee = (allowed & SoulMonologueSituationMask.MeleeApproach) != 0;
            if (sampleMelee) meleeSampleTimer += elapsed; else { meleeSampleTimer = 0f; previousPositions.Clear(); }
            var doSample = sampleMelee && meleeSampleTimer >= settings.meleeSampleInterval;
            currentPositions.Clear();
            seen.Clear();

            int enemies = 0, sectorMask = 0, rangedCandidates = 0, others = 0, approachers = 0;
            for (var i = 0; i < count; i++)
            {
                var collider = buffer[i];
                if (collider == null) continue;
                var life = collider.GetComponentInParent<EnemyLifecycle2D>();
                // 여러 충돌체를 가진 같은 적은 적 단위로 한 번만 센다.
                if (life == null || !seen.Add(life.GetInstanceID()) || !IsCountableEnemy(life)) continue;
                var position = (Vector2)life.transform.position;
                var offset = position - player;
                var distance = offset.magnitude;
                if (distance <= settings.surroundRadius)
                {
                    enemies++;
                    sectorMask |= 1 << SoulMonologueSituationMath.SectorIndex(offset.x, offset.y);
                }
                var ranged = life.TryGetComponent<EnemyRangedAttackAdapter>(out _);
                if (ranged)
                {
                    if (distance <= settings.rangedRadius && !MobElite.IsEliteObject(life.gameObject)) rangedCandidates++;
                }
                else if (sampleMelee && distance <= settings.meleeRadius)
                {
                    var id = life.GetInstanceID();
                    currentPositions[id] = position;
                    if (doSample && previousPositions.TryGetValue(id, out var before) && life.Definition != null
                        && distance > life.Definition.AttackRange)
                    {
                        var gain = SoulMonologueSituationMath.EnemyApproach(before.x, before.y, position.x, position.y, player.x, player.y);
                        if (gain / meleeSampleTimer >= settings.meleeMinApproachSpeed) approachers++;
                    }
                }
                if (distance <= radius) others++;
            }

            LastSurroundEnemies = enemies; LastSurroundSectors = SoulMonologueSituationMath.BitCount(sectorMask);
            LastRangedThreats = rangedCandidates; LastMeleeApproachers = approachers;

            surroundHeld = (allowed & SoulMonologueSituationMask.Surrounded) != 0
                && SoulMonologueSituationMath.IsSurrounded(enemies, sectorMask, settings.surroundMinEnemies, settings.surroundMinSectors)
                ? surroundHeld + elapsed : 0f;
            // 다른 적 수: 검색 반경 안의 살아 있는 적 중 원거리 후보 자신을 뺀 수(원거리 후보는 최대 한 마리만 빼도 충분하다).
            var othersExcludingRanged = rangedCandidates > 0 ? others - 1 : others;
            rangedHeld = (allowed & SoulMonologueSituationMask.RangedThreat) != 0 && rangedCandidates > 0 && othersExcludingRanged >= settings.rangedMinOthers
                ? rangedHeld + elapsed : 0f;
            if (!sampleMelee) meleeHeld = 0f;
            else if (doSample)
            {
                meleeHeld = approachers >= settings.meleeMinApproachers ? meleeHeld + meleeSampleTimer : 0f;
                meleeSampleTimer = 0f;
                (previousPositions, currentPositions) = (currentPositions, previousPositions);
            }
        }

        // 살아 있는 일반 적(보스·아군 제외).
        private static bool IsCountableEnemy(EnemyLifecycle2D life)
        {
            var health = life.Health;
            if (health == null || !health.IsAlive || life.Definition == null) return false;
            if (MobHealthBar.IsBossId(life.Definition.Id)) return false;
            return life.Brain == null || !life.Brain.IsAlly;
        }
    }
}
