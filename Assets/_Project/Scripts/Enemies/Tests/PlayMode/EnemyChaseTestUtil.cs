#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>우회 접근(AD-Q10 임시안)과 무관하게 "대상을 향한 직선 접근"을 가정하는 테스트용 보조.</summary>
    public static class EnemyChaseTestUtil
    {
        /// <summary>에셋은 건드리지 않고, 이 인스턴스만 직선 추적하는 정의 복제본으로 다시 설정한다.</summary>
        public static void PinStraight(EnemyLifecycle2D actor, Transform target)
        {
            var clone = Object.Instantiate(actor.Definition);
            var so = new SerializedObject(clone);
            so.FindProperty("chaseStyle").enumValueIndex = (int)EnemyChaseStyle.Straight;
            so.ApplyModifiedPropertiesWithoutUndo();
            actor.Configure(clone, target);
        }
    }
}
#endif
