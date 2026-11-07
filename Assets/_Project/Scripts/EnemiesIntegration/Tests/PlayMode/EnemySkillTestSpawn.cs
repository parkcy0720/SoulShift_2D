#if UNITY_EDITOR
using System.Linq;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적 스킬이 필요한 시험용 생성 도우미(#290). 프리팹 기본값은 허용 목록이 비어 스킬을 설치하지 않으므로,
    /// 비활성 보관소 아래에서 만들어 설치기 Awake 전에 허용 목록을 채운 뒤 꺼낸다. 프리팹 에셋은 수정하지 않는다.
    /// allowed가 null이면 각 항목의 스킬 세트 전부, 아니면 그 ID만 허용한다.
    /// </summary>
    internal static class EnemySkillTestSpawn
    {
        public static GameObject Instantiate(GameObject prefab, Vector3 position, Quaternion rotation, string[] allowed = null)
        {
            var holder = new GameObject("SkillSpawnHolder");
            holder.SetActive(false);
            var instance = Object.Instantiate(prefab, holder.transform);
            var installer = instance.GetComponent("EnemySkillSetInstaller");
            if (installer != null)
            {
                var data = new SerializedObject(installer);
                var entries = data.FindProperty("entries");
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var set = (GameObject)entry.FindPropertyRelative("skillSet").objectReferenceValue;
                    var ids = allowed ?? set.GetComponentsInChildren<AutoSkillBehaviour>(true).Select(k => k.ConfiguredDefinition.Id).ToArray();
                    var list = entry.FindPropertyRelative("allowedSkillIds");
                    list.arraySize = ids.Length;
                    for (int j = 0; j < ids.Length; j++) list.GetArrayElementAtIndex(j).stringValue = ids[j];
                }

                data.ApplyModifiedPropertiesWithoutUndo();
            }

            instance.transform.SetParent(null);
            instance.transform.SetPositionAndRotation(position, rotation);
            Object.DestroyImmediate(holder);
            return instance;
        }

        public static GameObject Instantiate(GameObject prefab) => Instantiate(prefab, Vector3.zero, Quaternion.identity);
    }
}
#endif
