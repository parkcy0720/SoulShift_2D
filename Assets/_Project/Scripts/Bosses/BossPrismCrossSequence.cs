using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    public enum BossPrismCrossStep
    {
        Idle,
        /// <summary>십자 예고선이 고정된 채 보인다(회전 방향·범위 표시). 판정 없음.</summary>
        Telegraph,
        /// <summary>두 광선이 발사되며 천천히 회전한다. 판정 구간.</summary>
        Fire,
        Done
    }

    /// <summary>
    /// 교차 광선(PrismCross, 제안·팀 합의 대기)의 단계와 회전 각도만 다룬다: 예고(고정) → 발사(회전) → 완료.
    /// 중심 위치·판정·표시는 모른다. 시작 각도와 회전 방향은 예고가 시작될 때 정해져 바뀌지 않는다(= 플레이어가 읽을 수 있다).
    /// 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐른다(일시정지 중에는 호출하지 않으면 멈춘다).
    /// 수치(발사 시간·회전량)는 모두 임시값(TBD)이다. 예고 시간은 스케줄러가 맡으므로 여기에는 없다.
    /// </summary>
    public sealed class BossPrismCrossSequence
    {
        private readonly float fireSeconds;
        private readonly float totalRotation;
        private float elapsed;

        public BossPrismCrossSequence(float fireSeconds, float rotationDegrees)
        {
            this.fireSeconds = Mathf.Max(0.01f, fireSeconds);
            totalRotation = Mathf.Max(0f, rotationDegrees);
        }

        public BossPrismCrossStep Step { get; private set; }

        /// <summary>예고 때 정해진 시작 각도(첫 광선, 도).</summary>
        public float StartDegrees { get; private set; }

        /// <summary>+1 반시계, -1 시계.</summary>
        public int Direction { get; private set; } = 1;

        /// <summary>지금 첫 광선의 각도(둘째 광선은 +90도).</summary>
        public float AngleDegrees => BossPrismCrossMath.RotatedAngle(StartDegrees, totalRotation, Direction, Progress);

        /// <summary>발사가 끝난 각도(예고 때부터 알 수 있다).</summary>
        public float EndDegrees => BossPrismCrossMath.RotatedAngle(StartDegrees, totalRotation, Direction, 1f);

        /// <summary>발사 진행(0~1). 발사 전은 0, 끝나면 1.</summary>
        public float Progress => Step == BossPrismCrossStep.Done ? 1f : Mathf.Clamp01(elapsed / fireSeconds);

        public float FireSeconds => fireSeconds;

        public event Action<BossPrismCrossStep> StepStarted;
        public event Action Completed;

        /// <summary>예고 시작: 각도와 회전 방향을 고정한다. 진행 중이면 처음부터 다시 시작한다.</summary>
        public void BeginTelegraph(float startDegrees, int direction)
        {
            StartDegrees = startDegrees;
            Direction = direction < 0 ? -1 : 1;
            elapsed = 0f;
            Step = BossPrismCrossStep.Telegraph;
            StepStarted?.Invoke(BossPrismCrossStep.Telegraph);
        }

        /// <summary>발사 시작. 예고 없이 바로 오면(예고 0초) 지금 각도·방향으로 시작한다.</summary>
        public void BeginFire()
        {
            elapsed = 0f;
            Step = BossPrismCrossStep.Fire;
            StepStarted?.Invoke(BossPrismCrossStep.Fire);
        }

        /// <summary>발사 중에만 시간이 흐른다. 시간이 다 되면 Done과 Completed를 한 번 낸다.</summary>
        public void Tick(float deltaTime)
        {
            if (Step != BossPrismCrossStep.Fire || deltaTime <= 0f)
            {
                return;
            }

            elapsed += deltaTime;
            if (elapsed < fireSeconds - 0.000001f)
            {
                return;
            }

            elapsed = fireSeconds;
            Step = BossPrismCrossStep.Done;
            StepStarted?.Invoke(BossPrismCrossStep.Done);
            if (Step == BossPrismCrossStep.Done)
            {
                Completed?.Invoke();
            }
        }

        /// <summary>이벤트 없이 처음 상태로 돌린다(사망·새 런·비활성).</summary>
        public void Cancel()
        {
            Step = BossPrismCrossStep.Idle;
            elapsed = 0f;
        }
    }
}
