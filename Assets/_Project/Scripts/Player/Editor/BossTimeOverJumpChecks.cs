using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Player.Editor
{
    /// <summary>
    /// 시간 종료 보스 점프 일격(#686)의 계산 함수·데이터 점검. 화면 없이 돌아가는 단위 점검이다.
    /// 메뉴 Tools/SoulShift/Check Boss Time Over Jump 또는 batch -executeMethod SoulShift.Player.Editor.BossTimeOverJumpChecks.Run.
    /// 흐름(대사→점프→Kill, 정지, 재시작, 3보스)은 BossTimeOverJumpPlayModeTests가 실제 GameFlow·플레이어 프리팹으로 본다.
    /// </summary>
    public static class BossTimeOverJumpChecks
    {
        private static int checks;

        [MenuItem("Tools/SoulShift/Check Boss Time Over Jump")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            checks = 0;
            Directions();
            Stages();
            GroundAndHeight();
            Gate();
            Data();
            return $"BossTimeOverJumpChecks PASS {checks}개";
        }

        private static void Check(bool ok, string message)
        {
            checks++;
            if (!ok) throw new System.Exception("BossTimeOverJumpChecks 실패: " + message);
        }

        private static void Directions()
        {
            // 방향 번호: 0 S 1 SW 2 W 3 NW 4 N 5 NE 6 E 7 SE (보스에서 플레이어를 바라보는 방향).
            var o = Vector2.zero;
            var cases = new (Vector2 to, int expect, string name)[]
            {
                (new Vector2(0, -5), 0, "아래 S"), (new Vector2(-5, -5), 1, "왼아래 SW"), (new Vector2(-5, 0), 2, "왼 W"),
                (new Vector2(-5, 5), 3, "왼위 NW"), (new Vector2(0, 5), 4, "위 N"), (new Vector2(5, 5), 5, "오른위 NE"),
                (new Vector2(5, 0), 6, "오른 E"), (new Vector2(5, -5), 7, "오른아래 SE"),
            };
            foreach (var c in cases) Check(BossTimeOverJumpMath.PickDirection(o, c.to) == c.expect, "방향 " + c.name);

            // 경계 22.5도 근처, 비스듬한 값은 가까운 쪽.
            Check(BossTimeOverJumpMath.PickDirection(o, new Vector2(1f, -5f)) == 0, "거의 아래는 S");
            Check(BossTimeOverJumpMath.PickDirection(o, new Vector2(5f, 1f)) == 6, "거의 오른쪽은 E");
            // 보스 위치가 원점이 아니어도 상대 방향.
            Check(BossTimeOverJumpMath.PickDirection(new Vector2(10, 10), new Vector2(10, 14)) == 4, "상대 위치 N");
            // 같은 위치는 fallback.
            Check(BossTimeOverJumpMath.PickDirection(o, o, 3) == 3, "같은 위치는 fallback");
            Check(BossTimeOverJumpMath.PickDirection(o, o) == 0, "fallback 기본 S");

            // EnemyAnimator2D와 같은 번호 규칙인지(모든 각도).
            for (var deg = 0; deg < 360; deg += 7)
            {
                var v = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));
                Check(BossTimeOverJumpMath.PickDirection(o, v) == SoulShift.Enemies.EnemyAnimator2D.DirectionFromVector(v), "EnemyAnimator2D 규칙과 같음 " + deg);
            }
        }

        private static void Stages()
        {
            const float d = 2.2f, c = .3f, r = .62f, a = .08f, v = .14f;
            Check(BossTimeOverJumpMath.StageAt(0f, d, c, r, a, v) == BossTimeOverJumpStage.Dialogue, "0초 대사");
            Check(BossTimeOverJumpMath.StageAt(2.19f, d, c, r, a, v) == BossTimeOverJumpStage.Dialogue, "대사 끝 직전");
            Check(BossTimeOverJumpMath.StageAt(2.2f, d, c, r, a, v) == BossTimeOverJumpStage.Crouch, "웅크림 시작");
            Check(BossTimeOverJumpMath.StageAt(2.51f, d, c, r, a, v) == BossTimeOverJumpStage.Rise, "상승 시작");
            Check(BossTimeOverJumpMath.StageAt(3.13f, d, c, r, a, v) == BossTimeOverJumpStage.Apex, "정점 시작");
            Check(BossTimeOverJumpMath.StageAt(3.21f, d, c, r, a, v) == BossTimeOverJumpStage.Dive, "급강하 시작");
            Check(BossTimeOverJumpMath.StageAt(3.35f, d, c, r, a, v) == BossTimeOverJumpStage.Landed, "착지");
            Check(Mathf.Abs(BossTimeOverJumpMath.TotalSeconds(d, c, r, a, v) - 3.34f) < .001f, "전체 길이");
            Check(BossTimeOverJumpMath.StageAt(0f, 0f, c, r, a, v) == BossTimeOverJumpStage.Crouch, "대사 0초면 바로 웅크림");
            Check(Mathf.Abs(BossTimeOverJumpMath.StageProgress(2.35f, d, c, r, a, v, BossTimeOverJumpStage.Crouch) - .5f) < .001f, "단계 진행률");
        }

        private static void GroundAndHeight()
        {
            const float peak = 5f;
            Check(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Crouch, .5f) == 0f, "웅크림 중 바닥 이동 없음");
            Check(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Rise, 0f) == 0f, "상승 시작 0");
            Check(Mathf.Approximately(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Rise, 1f, .85f), .85f), "상승 끝 85%");
            Check(Mathf.Approximately(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Apex, .5f, .85f), .85f), "정점 유지");
            Check(Mathf.Approximately(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Dive, 1f, .85f), 1f), "급강하 끝 100%");
            Check(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Landed, 0f) == 1f, "착지 후 100%");

            // 바닥 이동은 단조 증가, 높이는 0 -> peak -> 0.
            var last = 0f;
            for (var s = 0; s <= 10; s++)
            {
                var g = BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Rise, s / 10f);
                Check(g >= last, "상승 중 바닥 이동은 줄어들지 않음");
                last = g;
            }

            Check(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Crouch, 1f, peak) == 0f, "웅크림 높이 0");
            Check(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Rise, 0f, peak) == 0f, "상승 시작 높이 0");
            Check(Mathf.Approximately(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Rise, 1f, peak), peak), "상승 끝 최고 높이");
            Check(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Apex, .3f, peak) == peak, "정점 유지");
            Check(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Dive, 1f, peak) == 0f, "급강하 끝 높이 0");
            Check(BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Landed, 0f, peak) == 0f, "착지 높이 0");
            // 분리: 정점에서 높이는 최대인데 바닥 이동은 목표에 미도달이어야 한다.
            Check(BossTimeOverJumpMath.GroundProgress(BossTimeOverJumpStage.Apex, .5f) < 1f && BossTimeOverJumpMath.AirHeight(BossTimeOverJumpStage.Apex, .5f, peak) == peak, "바닥 경로와 높이는 별개");
            Check(BossTimeOverJumpMath.ShadowScale(0f, peak) == 1f && Mathf.Approximately(BossTimeOverJumpMath.ShadowScale(peak, peak, .45f), .45f), "그림자 배율");

            Check(BossTimeOverJumpMath.LandingTarget(new Vector2(3, 4)) == new Vector2(3, 4), "착지 위치는 시작 시점 플레이어 위치로 고정");
        }

        private static void Gate()
        {
            Check(BossTimeOverJumpMath.ShouldAdvance(true, false), "TimeOver만이면 진행");
            Check(!BossTimeOverJumpMath.ShouldAdvance(true, true), "다른 정지 사유가 있으면 멈춤");
            Check(!BossTimeOverJumpMath.ShouldAdvance(false, false), "TimeOver 정지가 아니면 멈춤");
        }

        private static void Data()
        {
            var data = AssetDatabase.LoadAssetAtPath<BossTimeOverJumpData>(BossTimeOverJumpArtImporter.DataPath);
            Check(data != null, "데이터 에셋 존재");
            Check(data.riseSeconds > .6f && data.riseSeconds < .64f && data.apexSeconds > .07f && data.apexSeconds < .09f && data.diveSeconds > .13f && data.diveSeconds < .15f, "시간 예시값");
            Check(data.bosses.Length == 3, "보스 3종");
            var lines = new[] { "도망은 여기까지다. 운명을 받아들여라.", "관찰 종료. 네게 더 이상의 기회는 없다.", "우매한 자여. 발악은 여기까지다." };
            for (var b = 0; b < 3; b++)
            {
                var e = data.Find(b);
                Check(e != null && e.line == lines[b], "보스 " + b + " 대사");
                Check(e.spriteScale > .1f && e.spriteScale < 1.5f, "보스 " + b + " 배율 범위 " + e.spriteScale);
                foreach (var set in new[] { e.crouch, e.air, e.dive, e.land })
                {
                    Check(set.directions.Length == 8, "방향 8개");
                    for (var d = 0; d < 8; d++)
                    {
                        var s = set.directions[d];
                        Check(s != null, $"보스 {b} 자세 그림 {d} 존재");
                        Check(Mathf.Approximately(s.pixelsPerUnit, 32f), "32 PPU");
                        Check(s.texture.filterMode == FilterMode.Point, "Point 필터");
                        Check(s.pivot.y < s.rect.height * .5f && s.pivot.x > s.rect.width * .3f && s.pivot.x < s.rect.width * .7f, "피벗이 발 위치(아래 가운데)");
                    }
                }
            }
        }
    }
}
