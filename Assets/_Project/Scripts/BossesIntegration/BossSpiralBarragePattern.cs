using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 나선형 탄막(#360, 제안, 팀 합의 대기). 기존 방사형(BossPatternKind.Radial)은 그대로 두고 별도 패턴으로 더한다.
    /// 흐름: 예고(스케줄러 예고 단계, 팔 방향 선을 팔마다 하나씩 표시) → 실행 시작과 함께 예고가 지워지고 첫 발사 →
    /// 발사 간격마다 팔 수만큼 탄을 쏘며 한 번에 stepDegrees씩 회전 → 마지막 발사 뒤 짧은 마무리 → 끝.
    /// 시작 각도는 예고가 시작될 때의 플레이어 방향이다. 각도·간격 계산은 BossSpiralMath·BossSpiralBarrageSequence(순수 C#)가 맡는다.
    /// 탄은 BossSpiralProjectileFirer가 EnemyProjectile2D로 쏜다. 탄 하나는 한 번 닿으면 사라지고 피해는 그때 최대 1회다
    /// (영혼·무적은 PlayerStateController.TakeDamage가 처리하므로 모듈은 영혼 여부를 따로 보지 않는다).
    /// 정지·사망·새 런·게임 오버·비활성에서는 컨트롤러가 Cancel을 불러 예고와 탄을 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 SpiralBarrage를 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController), typeof(BossSpiralProjectileFirer))]
    public sealed class BossSpiralBarragePattern : MonoBehaviour, IBossPatternModule
    {
        // 스케줄러 실행 시간은 프레임 오차로 마지막 발사가 잘리지 않게 여유를 둔다. 끝나는 시점은 Completed의 host.EndPattern이 정한다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("나선형 탄막 (임시값, TBD, #360)")]
        [SerializeField, Range(1, 8), Tooltip("동시에 뻗는 팔 수. 팔은 360÷수 간격으로 벌어진다.")] private int armCount = 2;
        [SerializeField, Range(1, 200), Tooltip("발사 횟수(한 번에 팔 수만큼 쏜다). 총 탄 수 = 횟수 × 팔 수.")] private int volleyCount = 24;
        [SerializeField, Min(0.02f), Tooltip("발사 사이 간격(초).")] private float intervalSeconds = 0.12f;
        [SerializeField, Tooltip("발사 한 번마다 도는 각도(도). 회전 속도 = 각도 ÷ 간격.")] private float stepDegrees = 14f;
        [SerializeField, Tooltip("시계 방향이면 켠다.")] private bool clockwise = true;
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 스케줄러 예고 단계로 쓴다.")] private float telegraphSeconds = 0.9f;
        [SerializeField, Min(0.01f), Tooltip("마지막 발사 뒤 패턴이 끝나기까지 남는 시간(초).")] private float endSeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 탄 피해 배율(탄 하나에 최대 1회). 탄이 많아 방사형(1.0)보다 낮게 둔다.")] private float damageMultiplier = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("예고 선 길이(유닛).")] private float telegraphLength = 5f;
        [SerializeField, Min(0.1f), Tooltip("예고 선 폭(유닛).")] private float telegraphWidth = 0.5f;
        [SerializeField, Tooltip("예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private readonly List<GameObject> armTelegraphs = new List<GameObject>(8);
        private BossPatternController host;
        private BossSpiralProjectileFirer firer;
        private BossSpiralBarrageSequence sequence;
        private float startAngle;
        private bool aimed;

        public BossPatternKind Kind => BossPatternKind.SpiralBarrage;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossSpiralStep Step => sequence != null ? sequence.Step : BossSpiralStep.Idle;

        /// <summary>이번 패턴에서 지금까지 쏜 발사(팔 묶음) 수.</summary>
        public int VolleysFired => sequence != null ? sequence.VolleysFired : 0;

        /// <summary>이번 패턴에서 지금까지 쏜 탄 수(Cancel·Finished에서 0으로 돌아간다).</summary>
        public int ShotsFired { get; private set; }

        public int ArmCount => BossSpiralMath.ClampArms(armCount);
        public int VolleyCount => volleyCount;
        public float StartAngle => startAngle;
        public float RotationSpeed => BossSpiralMath.RotationSpeed(stepDegrees, intervalSeconds);

        /// <summary>예고로 지금 떠 있는 선 수(테스트·표시용).</summary>
        public int TelegraphCount
        {
            get
            {
                armTelegraphs.RemoveAll(t => t == null);
                return armTelegraphs.Count;
            }
        }

        private BossSpiralBarrageSequence NewSequence() => new BossSpiralBarrageSequence(volleyCount, intervalSeconds, endSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            firer = GetComponent<BossSpiralProjectileFirer>();
            if (sequence != null)
            {
                sequence.VolleyFired -= OnVolleyFired;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.VolleyFired += OnVolleyFired;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
            ShowTelegraphs();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 시작 각도를 정한다.
            if (!aimed)
            {
                Aim();
            }

            ShotsFired = 0;
            if (firer != null)
            {
                firer.ResolveBounds();
            }

            host.PlayTimed(FinalBossMotion.RadialCast, BossSpiralMath.Direction(startAngle));
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
        }

        public void FixedTick()
        {
        }

        public void Finished()
        {
            // 이미 날아가는 탄은 수명·경계까지 남긴다(방사형과 같은 규칙). 취소(Cancel)만 탄을 지운다.
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
            if (firer != null)
            {
                firer.ClearAll();
            }
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ClearTelegraphs();
            aimed = false;
            ShotsFired = 0;
        }

        private void Aim()
        {
            aimed = true;
            startAngle = BossSpiralMath.AngleOf(host.DirectionToTarget());
        }

        private void OnVolleyFired(int volleyIndex)
        {
            int arms = ArmCount;
            var origin = (Vector2)transform.position;
            BossAttackVfx.SpiralMuzzleFlash(origin, host != null ? host.gameObject : gameObject);
            for (int arm = 0; arm < arms; arm++)
            {
                float angle = BossSpiralMath.ArmAngle(startAngle, volleyIndex, stepDegrees, arm, arms, clockwise);
                if (firer != null && firer.Fire(origin, BossSpiralMath.Direction(angle), host.ScaledDamage(damageMultiplier), transform))
                {
                    ShotsFired++;
                }
            }
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        /// <summary>팔마다 시작 방향으로 선 하나. 실행이 시작되면 컨트롤러가 추가 예고를 모두 지운다.</summary>
        private void ShowTelegraphs()
        {
            ClearTelegraphs();
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            var scale = BossTelegraphScale.Charge(telegraphWidth, telegraphLength);
            if (prefab == null || scale == Vector2.zero)
            {
                return;
            }

            int arms = ArmCount;
            for (int arm = 0; arm < arms; arm++)
            {
                float angle = BossSpiralMath.ArmAngle(startAngle, 0, stepDegrees, arm, arms, clockwise);
                var direction = BossSpiralMath.Direction(angle);
                var position = (Vector2)host.transform.position + direction * (telegraphLength * 0.5f);
                var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction));
                var created = host.CreateAttachedExtraTelegraph(prefab, position, rotation, new Vector3(scale.x, scale.y, 1f));
                if (created != null)
                {
                    armTelegraphs.Add(created);
                }
            }
        }

        private void ClearTelegraphs()
        {
            if (host != null)
            {
                for (int i = 0; i < armTelegraphs.Count; i++)
                {
                    host.RemoveExtraTelegraph(armTelegraphs[i]);
                }
            }

            armTelegraphs.Clear();
        }
    }
}
