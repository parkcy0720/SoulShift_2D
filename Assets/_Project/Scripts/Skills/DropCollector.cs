using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent]
    public sealed class DropCollector : MonoBehaviour
    {
        [SerializeField] private DropSystem drops;
        [SerializeField] private CoinWallet wallet;
        [SerializeField, Tooltip("선택 사항: A의 회복 수신기. 미연결/비활성 시 물약을 이동·소비하지 않습니다.")]
        private PotionReceiver potionReceiver;
        [SerializeField] private DropCollectionSource source;
        [SerializeField, Tooltip("미설정 0. 합의한 자석 반경(월드 유닛)을 입력합니다.")]
        private float magnetRadius;
        [SerializeField, Tooltip("미설정 0. 합의한 이동 속도(월드 유닛/초)를 입력합니다.")]
        private float magnetSpeed;
        [SerializeField, Tooltip("미설정 0. 자석 반경 이하의 획득 거리를 입력합니다.")]
        private float pickupRadius;

        [SerializeField, Tooltip("선택 사항: 실제 게임 카메라. 화면 밖 드롭의 수집 검사를 생략합니다. 미지정/비활성 시 기존 방식으로 처리합니다.")]
        private Camera sleepCamera;
        [SerializeField, Min(0f), Tooltip("화면 가장자리에서 깨어 있을 여유 거리(월드 유닛). 드롭 중심 기준이며 팀 설정값을 사용합니다.")]
        private float sleepMargin;

        private readonly Plane[] awakePlanes = new Plane[6];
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
                // Build once per pass. No Renderer.isVisible: Scene view/other cameras must
                // not wake drops. Sleeping objects stay active, owned, and resettable.
                var useSleep = sleepCamera != null && sleepCamera.isActiveAndEnabled
                    && sleepMargin >= 0f && !float.IsInfinity(sleepMargin);
                if (useSleep) GeometryUtility.CalculateFrustumPlanes(sleepCamera, awakePlanes);
                drops.CopyItemsTo(snapshot, useSleep ? awakePlanes : null, sleepMargin);
                foreach (var entry in snapshot)
                {
                    // Re-read after each payout: a Changed listener may pause/end/reset the run.
                    if (!isActiveAndEnabled || drops == null || !drops.isActiveAndEnabled
                        || wallet == null || Time.timeScale <= 0f || !Eligible()) break;
                    if (!entry.IsCurrent) continue;
                    var item = entry.Item;
                    if (item.Kind != DropKind.Coin
                        && (item.Kind != DropKind.Potion || !source.CanCollectPotion || potionReceiver == null
                            || !potionReceiver.isActiveAndEnabled)) continue;
                    var target = source.Position;
                    var position = item.transform.position;
                    if (!Finite(target) || !Finite(position)) continue;
                    // This is a 2D game; sprite sorting depth does not affect pickup distance.
                    target.z = position.z;
                    var distance = Vector2.Distance(position, target);
                    if (distance > magnetRadius) continue;
                    item.transform.position = Vector3.MoveTowards(position, target, step);
                    if (Vector2.Distance(item.transform.position, target) <= pickupRadius)
                    {
                        if (item.Kind == DropKind.Coin) drops.TryCollectCoin(item, wallet);
                        else drops.TryCollectPotion(item, potionReceiver);
                    }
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
