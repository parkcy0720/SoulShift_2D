using System;
using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>플레이어 프리팹에 PlayerStatusIndicator를 붙이고 #189의 상태이상 표시 프리팹 3개를 연결한다. 재실행해도 안전하다.</summary>
    public static class PlayerStatusIndicatorSetup
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string FeedbackPrefabFolder = "Assets/_Project/Art/CombatFeedback/v1/Prefabs";

        [MenuItem("Tools/SoulShift/Art/Apply Player Status Indicator")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");

            var stun = Load("Status_Stun");
            var slow = Load("Status_Slow");
            var knockback = Load("Status_Knockback");

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var indicator = root.GetComponent<PlayerStatusIndicator>();
                if (indicator == null) indicator = root.AddComponent<PlayerStatusIndicator>();
                var data = new SerializedObject(indicator);
                data.FindProperty("stunPrefab").objectReferenceValue = stun;
                data.FindProperty("slowPrefab").objectReferenceValue = slow;
                data.FindProperty("knockbackPrefab").objectReferenceValue = knockback;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("Player status indicator applied: stun, slow and knockback prefabs linked. Shared Scenes and enemy prefabs unchanged.");
        }

        private static GameObject Load(string name)
        {
            var path = $"{FeedbackPrefabFolder}/{name}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("Missing feedback prefab: " + path);
            return prefab;
        }
    }
}
