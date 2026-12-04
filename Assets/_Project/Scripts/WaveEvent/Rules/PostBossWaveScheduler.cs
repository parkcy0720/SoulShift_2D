namespace SoulShift.WaveEvent
{
    /// <summary>
    /// 보스 처치 웨이브의 시작 예약(#738). 보스를 처치하면 웨이브를 바로 시작하지 않고 지연 시간 뒤에 시작해,
    /// 처치 슬로우(#725)와 처치 대사(#693)가 끝난 다음에 웨이브 경고·사이렌·적 생성이 나오게 한다.
    /// 예약·취소·실행을 이 클래스 한 곳에 모았다. 나중에 고정 지연 대신 "대사 종료 신호"로 바꿀 때는
    /// Tick의 시간 계산 대신 신호를 받는 곳에서 <see cref="Release"/>를 부르면 된다.
    /// 시간은 호출하는 쪽이 정한 시계(실제 시간)로 흘려 보낸다. 이 클래스는 Unity 객체를 쓰지 않는다.
    /// </summary>
    public sealed class PostBossWaveScheduler
    {
        /// <summary>기본 지연(초). 슬로우 2초 + 처치 대사 4.4초(2줄 × 2.2초) + 여유 0.6초. 임시값(TBD).</summary>
        public const float DefaultDelaySeconds = 7f;

        private float remaining;

        /// <summary>예약된 웨이브가 있는지.</summary>
        public bool IsPending { get; private set; }

        /// <summary>예약된 웨이브가 엘리트를 켜는지.</summary>
        public bool PendingElite { get; private set; }

        /// <summary>시작까지 남은 시간(초). 예약이 없으면 0.</summary>
        public float Remaining => IsPending ? remaining : 0f;

        /// <summary>
        /// 웨이브 시작을 예약한다. 이미 예약이 있으면 새로 만들지 않고 엘리트만 합친다(같은 이벤트가 두 번 와도 예약은 하나).
        /// 새 예약을 만들었으면 true.
        /// </summary>
        public bool Schedule(float delaySeconds, bool withElite)
        {
            if (IsPending)
            {
                PendingElite |= withElite;
                return false;
            }

            IsPending = true;
            PendingElite = withElite;
            remaining = delaySeconds > 0f ? delaySeconds : 0f;
            return true;
        }

        /// <summary>예약을 취소한다(새 런·게임 오버·타이틀 복귀).</summary>
        public void Cancel()
        {
            IsPending = false;
            PendingElite = false;
            remaining = 0f;
        }

        /// <summary>
        /// 시간을 흘린다. canRun이 false(사용자 일시정지 등)면 멈춘다. 지연이 끝나는 프레임에 true를 돌려주고 예약을 비운다(정확히 한 번).
        /// </summary>
        public bool Tick(float deltaSeconds, bool canRun, out bool withElite)
        {
            withElite = false;
            if (!IsPending || !canRun || deltaSeconds <= 0f)
            {
                return false;
            }

            remaining -= deltaSeconds;
            return remaining > 0f ? false : Release(out withElite);
        }

        /// <summary>남은 시간과 관계없이 지금 실행한다(신호 방식으로 바꿀 때의 진입점). 예약이 없으면 false.</summary>
        public bool Release(out bool withElite)
        {
            withElite = PendingElite;
            if (!IsPending)
            {
                return false;
            }

            Cancel();
            return true;
        }
    }
}
