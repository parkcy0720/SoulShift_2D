using System;
using SoulShift.SkillsIntegration;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>플레이어 프리팹에 C의 적 스킬 수신부(피해·기절·둔화·밀쳐내기)를 붙인다. 재실행해도 안전하다.</summary>
    public static class PlayerSkillReceiverSetup
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        [MenuItem("Tools/SoulShift/Player/Apply Skill Receivers")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Ensure<PlayerSkillDamageReceiver>(root);
                Ensure<PlayerStunSkillReceiver>(root);
                Ensure<PlayerSlowSkillReceiver>(root);
                Ensure<PlayerKnockbackSkillReceiver>(root);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Player skill receivers applied: damage, stun, slow, knockback.");
        }

        private static void Ensure<T>(GameObject root) where T : Component
        {
            if (root.GetComponent<T>() == null) root.AddComponent<T>();
        }
    }
}
