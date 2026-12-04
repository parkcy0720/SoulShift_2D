using UnityEngine;

namespace SoulShift.EnvironmentAttacks
{
    /// <summary>
    /// 플레이어 환경 공격의 예고 프리팹 참조 목록(#696). PlayerEnvironmentAttack은 ShopSlotWiring이 런타임에 만들어 Inspector로 프리팹을 넣을 수 없으므로,
    /// 기존 프리팹(Art/CombatFeedback/v1/Prefabs의 Telegraph_Area·Telegraph_Charge)을 GUID로 가리키는 이 에셋을 Resources에서 읽어 넣는다. 프리팹 자체는 옮기거나 복제하지 않는다.
    /// </summary>
    public sealed class EnvironmentAttackTelegraphPrefabs : ScriptableObject
    {
        public const string ResourcePath = "EnvironmentAttackTelegraphPrefabs";

        [SerializeField, Tooltip("원형 예고(화로 불꽃)")] private GameObject areaPrefab;
        [SerializeField, Tooltip("직선 예고(감시 광선·영혼 균열)")] private GameObject linePrefab;

        public GameObject AreaPrefab => areaPrefab;
        public GameObject LinePrefab => linePrefab;

        /// <summary>Resources의 목록을 실행기에 넣는다. 목록이 없거나 비어 있으면 아무것도 바꾸지 않는다(자리 표시자 도형 유지). 넣었으면 true.</summary>
        public static bool TryApply(PlayerEnvironmentAttack attack)
        {
            if (attack == null) return false;
            var list = Resources.Load<EnvironmentAttackTelegraphPrefabs>(ResourcePath);
            if (list == null || (list.areaPrefab == null && list.linePrefab == null)) return false;
            attack.SetTelegraphPrefabs(list.areaPrefab, list.linePrefab);
            return true;
        }
    }
}
