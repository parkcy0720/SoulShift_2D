using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>
    /// 회복 버섯의 개수 규칙(#561). 위치·그림은 모르고 "지금 몇 개가 있고 몇 개가 재생성을 기다리는지"만 센다.
    /// 시작하면 capacity개가 놓이고, 먹힌 버섯마다 respawnSeconds 뒤에 한 개가 다시 놓인다.
    /// 놓인 버섯과 기다리는 버섯의 합은 언제나 capacity를 넘지 않는다.
    /// 시간은 호출하는 쪽이 넘기는 deltaTime으로만 흐르므로 일시정지 중에는 호출하지 않으면 멈춘다.
    /// </summary>
    public sealed class HealMushroomPlan
    {
        private readonly List<float> waiting = new List<float>(8);
        private readonly int capacity;
        private readonly float respawnSeconds;

        public HealMushroomPlan(int capacity, float respawnSeconds)
        {
            this.capacity = Mathf.Max(1, capacity);
            this.respawnSeconds = Mathf.Max(0.01f, respawnSeconds);
        }

        public int Capacity => capacity;
        public float RespawnSeconds => respawnSeconds;

        /// <summary>지금 맵에 놓여 있어야 하는 버섯 수(아직 못 놓은 시작 분 포함).</summary>
        public int Live { get; private set; }

        /// <summary>재생성을 기다리는 버섯 수.</summary>
        public int Waiting => waiting.Count;

        /// <summary>새 런 시작: 모든 상태를 지우고 capacity개를 놓아야 한다고 알린다. 반환값은 놓을 개수다.</summary>
        public int StartRun()
        {
            waiting.Clear();
            Live = capacity;
            return capacity;
        }

        /// <summary>런이 끝났거나 초기화되어 버섯이 하나도 없어야 한다.</summary>
        public void Clear()
        {
            waiting.Clear();
            Live = 0;
        }

        /// <summary>버섯 하나가 먹혔다. 그 버섯의 재생성 타이머가 시작된다.</summary>
        public void Collected()
        {
            if (Live <= 0) return;
            Live--;
            waiting.Add(respawnSeconds);
        }

        /// <summary>
        /// 시간을 흘린다. 타이머가 끝난 만큼의 개수를 돌려주고 그만큼을 놓인 것으로 센다.
        /// 놓지 못했다면 <see cref="Defer"/>로 되돌린다.
        /// </summary>
        public int Tick(float deltaTime)
        {
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime)) return 0;
            var ready = 0;
            for (var i = waiting.Count - 1; i >= 0; i--)
            {
                waiting[i] -= deltaTime;
                if (waiting[i] > 0f) continue;
                waiting.RemoveAt(i);
                ready++;
            }

            Live += ready;
            return ready;
        }

        /// <summary>놓으려던 count개를 놓지 못했다(자리가 없음). 잠시 뒤 다시 시도하도록 짧은 대기로 되돌린다.</summary>
        public void Defer(int count, float retrySeconds)
        {
            count = Mathf.Min(count, Live);
            for (var i = 0; i < count; i++) waiting.Add(Mathf.Max(0.01f, retrySeconds));
            Live -= count;
        }
    }
}
