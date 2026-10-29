using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent]
    public sealed class DropCollector : MonoBehaviour
    {
        [SerializeField] private DropSystem drops;
        [SerializeField] private CoinWallet wallet;
        [SerializeField] private DropCollectionSource source;
        [SerializeField, Tooltip("미설정 0. 합의한 자석 반경(월드 유닛)을 입력합니다.")]
        private float magnetRadius;
        [SerializeField, Tooltip("미설정 0. 합의한 이동 속도(월드 유닛/초)를 입력합니다.")]
        private float magnetSpeed;
        [SerializeField, Tooltip("미설정 0. 자석 반경 이하의 획득 거리를 입력합니다.")]
        private float pickupRadius;

        private readonly List<DropSnapshot> snapshot = new List<DropSnapshot>();
        private bool processing;

        public bool IsConfigured => drops != null && wallet != null && source != null
            && Positive(magnetRadius) && Positive(magnetSpeed) && Positive(pickupRadius)
            && pickupRadius <= magnetRadius;

        private void Update() => ProcessDrops(Time.deltaTime);

        /// <summary>Uses scaled game seconds. Zero/invalid time never moves or consumes a drop.</summary>
        public void ProcessDrops(float deltaTime)
        {
            if (processing || !isActiveAndEnabled || !IsConfigured || !Positive(deltaTime)
                || Time.timeScale <= 0f || !drops.isActiveAndEnabled || !Eligible()) return;
            var step = magnetSpeed * deltaTime;
            if (!Positive(step)) return;

            processing = true;
            try
            {
                drops.CopyItemsTo(snapshot);
                foreach (var entry in snapshot)
                {
                    // Re-read after each payout: a Changed listener may pause/end/reset the run.
                    if (!isActiveAndEnabled || drops == null || !drops.isActiveAndEnabled
                        || wallet == null || Time.timeScale <= 0f || !Eligible()) break;
                    if (!entry.IsCurrent) continue;
                    var item = entry.Item;
                    if (item.Kind != DropKind.Coin) continue;
                    var target = source.Position;
                    var position = item.transform.position;
                    if (!Finite(target) || !Finite(position)) continue;
                    // This is a 2D game; sprite sorting depth does not affect pickup distance.
                    target.z = position.z;
                    var distance = Vector2.Distance(position, target);
                    if (distance > magnetRadius) continue;
                    item.transform.position = Vector3.MoveTowards(position, target, step);
                    if (Vector2.Distance(item.transform.position, target) <= pickupRadius)
                        drops.TryCollectCoin(item, wallet);
                }
            }
            finally
            {
                snapshot.Clear();
                processing = false;
            }
        }

        private bool Eligible() => source != null && source.isActiveAndEnabled && source.CanCollect;
        private static bool Positive(float value) => value > 0f && !float.IsInfinity(value);
        private static bool Finite(Vector3 v) => !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
    }
}
