using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스의 돌진 시작·종료 FX(dash_launch/dash_brake)와 등장 걸음 먼지(heavy_footstep_dust)를 이벤트 시점에 한 번씩 만든다(BossCompletion_v1).
    /// 돌진 FX 시트는 행(방향)에 이미 방향이 그려져 있어 방향 행만 고르고 회전하지 않는다. 기준점은 발(몸체 피벗 = Visual 위치)이다.
    /// 크기는 몸체와 같은 픽셀 밀도(PPU 32)라 Visual의 월드 배율을 따르고, 몸 아래(바닥)에 그린다.
    /// 만든 FX는 BossSpriteFx가 수명이 끝나면 스스로 지우고(일시정지 중 정지·새 런 파괴), 이 컴포넌트는 사망·비활성·파괴에서 ClearAll로 지운다.
    /// 배열이 비어 있으면 그 FX만 건너뛴다. 매 프레임 반복 생성하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossMovementFx : MonoBehaviour
    {
        [SerializeField, Tooltip("dash_launch_8dir 전체 48프레임(방향 행 우선, 방향×6열). 비우면 돌진 시작 FX 없음.")]
        private Sprite[] dashLaunchFrames;

        [SerializeField, Tooltip("dash_brake_8dir 전체 48프레임(방향 행 우선, 방향×6열). 비우면 돌진 종료 FX 없음.")]
        private Sprite[] dashBrakeFrames;

        [SerializeField, Tooltip("등장 무거운 걸음 먼지(heavy_footstep_dust) 6프레임. 비우면 걸음 먼지 없음.")]
        private Sprite[] stepDustFrames;

        private readonly List<BossSpriteFx> fxList = new List<BossSpriteFx>(4);
        private EnemyAnimator2D visual;
        private SpriteRenderer visualRenderer;

        /// <summary>지금 살아 있는 FX 수(읽기 전용, 테스트·표시용).</summary>
        public int FxCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < fxList.Count; i++)
                {
                    if (fxList[i] != null) count++;
                }

                return count;
            }
        }

        public bool HasStepDust => stepDustFrames != null && stepDustFrames.Length > 0;

        /// <summary>돌진 시작 FX를 한 번 만든다. direction은 돌진 방향(8방향 행을 고른다).</summary>
        public bool PlayDashLaunch(Vector2 direction) => PlayDash(dashLaunchFrames, direction);

        /// <summary>돌진 종료 FX를 한 번 만든다.</summary>
        public bool PlayDashBrake(Vector2 direction) => PlayDash(dashBrakeFrames, direction);

        /// <summary>등장 무거운 걸음 먼지를 한 번 만든다.</summary>
        public bool PlayStepDust()
        {
            return Spawn(stepDustFrames);
        }

        /// <summary>만들어 둔 FX를 모두 즉시 지운다(사망·새 런·비활성).</summary>
        public void ClearAll()
        {
            for (var i = 0; i < fxList.Count; i++)
            {
                if (fxList[i] != null)
                {
                    fxList[i].Cancel();
                }
            }

            fxList.Clear();
        }

        private void OnDisable() => ClearAll();

        private void OnDestroy() => ClearAll();

        private bool PlayDash(Sprite[] sheet, Vector2 direction)
        {
            if (sheet == null || sheet.Length < BossDustFxMath.Columns * BossDustFxMath.Rows)
            {
                return false;
            }

            var start = BossDustFxMath.RowStart(EnemyAnimator2D.DirectionFromVector(direction));
            var row = new Sprite[BossDustFxMath.Columns];
            System.Array.Copy(sheet, start, row, 0, row.Length);
            return Spawn(row);
        }

        private bool Spawn(Sprite[] frames)
        {
            if (frames == null || frames.Length == 0 || !isActiveAndEnabled)
            {
                return false;
            }

            Resolve();
            var origin = visual != null ? visual.transform.position : transform.position;
            var scale = visual != null ? Mathf.Abs(visual.transform.lossyScale.x) : 1f;
            var layerId = visualRenderer != null ? visualRenderer.sortingLayerID : 0;
            var order = (visualRenderer != null ? visualRenderer.sortingOrder : 0) - 1;
            var fx = BossSpriteFx.Play(frames, BossDustFxMath.Fps, origin, scale, layerId, order, gameObject.scene);
            if (fx == null)
            {
                return false;
            }

            fxList.RemoveAll(f => f == null);
            fxList.Add(fx);
            return true;
        }

        private void Resolve()
        {
            if (visual == null)
            {
                visual = GetComponentInChildren<EnemyAnimator2D>(true);
                visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            }
        }
    }
}
