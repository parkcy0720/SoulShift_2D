using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 교차 광선(PrismCross, 감찰관 새 패턴, 제안·팀 합의 대기)의 기하 계산. 순수 함수라 EditMode에서 확인한다.
    /// 중심에서 직선 두 줄이 수직(+)으로 놓이고, 각 직선은 중심 양쪽으로 맵 경계까지 간다(= 팔 4개).
    /// 각도는 도(degree), +X가 0도, 반시계가 +다.
    /// </summary>
    public static class BossPrismCrossMath
    {
        /// <summary>광선(직선) 개수. 항상 수직인 두 줄이다.</summary>
        public const int BeamCount = 2;

        /// <summary>base 각도에서 beamIndex번째 광선의 각도. 0번 = base, 1번 = base + 90도.</summary>
        public static float BeamAngle(float baseDegrees, int beamIndex) => baseDegrees + 90f * beamIndex;

        /// <summary>
        /// 시작 각도에서 총 회전량(도, 0 이상)을 방향(+1 반시계, -1 시계)으로 progress(0~1)만큼 돈 각도.
        /// </summary>
        public static float RotatedAngle(float startDegrees, float totalDegrees, int direction, float progress)
        {
            return startDegrees + Mathf.Sign(direction == 0 ? 1 : direction) * Mathf.Max(0f, totalDegrees) * Mathf.Clamp01(progress);
        }

        /// <summary>
        /// 한 광선의 두 팔 길이: 중심에서 angle 방향(forward)과 반대 방향(backward)으로 limit까지 가되 playable 안에서 자른다.
        /// hasBounds가 false면 둘 다 limit이다. 중심이 이미 영역 밖이면 해당 쪽이 0이다.
        /// </summary>
        public static void ArmLengths(bool hasBounds, Rect playable, Vector2 center, float angleDegrees, float limit, out float forward, out float backward)
        {
            var direction = BossBeamMath.Direction(angleDegrees);
            forward = BossBeamMath.Length(hasBounds, playable, center, direction, limit);
            backward = BossBeamMath.Length(hasBounds, playable, center, -direction, limit);
        }

        /// <summary>
        /// 점이 광선 안에 있는지: 중심 기준 광선 방향 좌표로 바꿔 앞쪽 forward·뒤쪽 backward 안, 가로로 width/2 안이면 true.
        /// 플레이어 충돌체 크기는 반영하지 않는다(실제 판정은 겹침 검사, 이 함수는 시험·표시용 기준).
        /// </summary>
        public static bool IsInsideBeam(Vector2 center, float angleDegrees, float width, float forward, float backward, Vector2 point)
        {
            var direction = BossBeamMath.Direction(angleDegrees);
            var offset = point - center;
            float along = Vector2.Dot(offset, direction);
            float across = direction.x * offset.y - direction.y * offset.x;
            return along >= -backward && along <= forward && Mathf.Abs(across) <= width * 0.5f;
        }

        /// <summary>
        /// 겹침 상자(OverlapBox) 인자: 중심에서 앞쪽 forward·뒤쪽 backward로 뻗는 광선을 하나의 회전 상자로 바꾼다.
        /// 상자 중심 = center + direction × (forward − backward)/2, 크기 = (forward + backward, width), 회전 = angle.
        /// </summary>
        public static void BeamBox(Vector2 center, float angleDegrees, float width, float forward, float backward, out Vector2 boxCenter, out Vector2 boxSize)
        {
            var direction = BossBeamMath.Direction(angleDegrees);
            boxCenter = center + direction * ((forward - backward) * 0.5f);
            boxSize = new Vector2(forward + backward, width);
        }
    }
}
