using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>보스 일회성 FX의 순수 계산(재생 프레임·크기). 시트 값은 A의 manifest 기준이다.</summary>
    public static class BossFxMath
    {
        public const float PixelsPerUnit = 32f;

        /// <summary>바닥 충격파 시트에서 보이는 원의 지름(px). 256px 칸 전체가 아니다(A의 manifest nativeVisibleDiameter).</summary>
        public const float ShockwaveVisibleDiameterPixels = 224f;

        /// <summary>
        /// 충격파 FX(칸 중앙 피벗)의 루트 스케일. 보이는 지름 224px이 실제 지름 2×반경(유닛)이 되게 한다.
        /// 반경 4(기본값)면 8/7배다. 반경이 0 이하이면 0.
        /// </summary>
        public static float ShockwaveFxScale(float radius)
        {
            return radius <= 0f ? 0f : radius * 2f * PixelsPerUnit / ShockwaveVisibleDiameterPixels;
        }

        /// <summary>
        /// 시작 후 elapsed초에 보여줄 프레임 번호. 마지막 프레임이 끝나면(반복하지 않는 FX) -1을 반환해 정리 시점을 알린다.
        /// fps나 프레임 수가 0 이하이거나 elapsed가 음수이면 -1.
        /// </summary>
        public static int FrameIndex(float elapsed, float fps, int frameCount)
        {
            if (fps <= 0f || frameCount <= 0 || elapsed < 0f)
            {
                return -1;
            }

            var index = Mathf.FloorToInt(elapsed * fps + 1e-4f);
            return index >= frameCount ? -1 : index;
        }

        /// <summary>FX 전체 길이(초). 정리 시점 계산용.</summary>
        public static float Duration(float fps, int frameCount)
        {
            return fps <= 0f || frameCount <= 0 ? 0f : frameCount / fps;
        }
    }
}
