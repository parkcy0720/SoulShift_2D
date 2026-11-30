using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.SkillsIntegration.Editor
{
    /// <summary>Preview Scene에서 실제 A/C API를 연결하는 Editor 회귀 검사. PlayMode 검증과 별개다.</summary>
    public static class PlayerSkillLossChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Soul Shift/Check Player Skill Loss Binding")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode에서 실행하세요.");
            Check(GameFlow.Instance == null, "활성 GameFlow가 없는 Edit mode에서 실행하세요.");
            var preview = EditorSceneManager.NewPreviewScene();
            var previousScale = Time.timeScale;
            var previousRandom = UnityEngine.Random.state;
            var assets = new List<UnityEngine.Object>();
            PlayerSkillLossBinding binding = null;
            GameObject owner = null;
            var passed = new List<string>();
            try
            {
                Time.timeScale = 1f;
                owner = new GameObject("PlayerSkillLossChecks");
                owner.SetActive(false);
                SceneManager.MoveGameObjectToScene(owner, preview);
                binding = owner.AddComponent<PlayerSkillLossBinding>();
                var player = owner.GetComponent<PlayerStateController>();
                var inventory = owner.GetComponent<SkillInventory>();
                Call(owner.GetComponent<PlayerMovement>(), "Awake");
                Call(player, "Awake");
                Call(binding, "Awake");
                var body = ScriptableObject.CreateInstance<BodyDefinition>();
                assets.Add(body);
                for (var i = 0; i < 3; i++)
                {
                    var skill = ScriptableObject.CreateInstance<SkillDefinition>();
                    assets.Add(skill);
                    typeof(SkillDefinition).GetField("id", Private).SetValue(skill, "binding-check-" + i);
                    Check(inventory.TryStore(skill, 5, out _), "스킬 저장 실패");
                }
                var changes = 0;
                inventory.Changed += () => changes++;

                Check(player.Form == PlayerForm.Soul && inventory.Count == 3, "초기 영혼에서 상실 발생");
                player.EnterBody(body);
                player.EnterBody(body);
                Check(inventory.Count == 3 && changes == 0, "직접 육체 교체에서 상실 발생");
                passed.Add("initial soul / direct body change preserve skills");

                player.ResetForNewRun();
                Check(inventory.Count == 3 && changes == 0, "A 상태 초기화가 스킬을 상실시킴");
                passed.Add("player reset does not count as body dissolution");

                player.EnterBody(body);
                Time.timeScale = 0f;
                Check(!player.LeaveBody(BodyLeaveReason.Voluntary)
                    && !player.LeaveBody(BodyLeaveReason.Collapse), "정지 중 이탈 허용");
                Check(inventory.Count == 3 && changes == 0, "정지 중 상실 발생");
                Time.timeScale = 1f;
                passed.Add("pause rejects both leave reasons without skill mutation");

                Check(player.LeaveBody(BodyLeaveReason.Voluntary), "자발 이탈 실패");
                Check(inventory.Count == 2 && changes == 1, "자발 이탈 1회에 상실/알림 1회 필요");
                foreach (var slot in inventory.Slots)
                    Check(slot.IsEmpty || slot.Level == 5, "남은 슬롯 레벨 변경");
                Check(!player.LeaveBody(BodyLeaveReason.Collapse)
                    && inventory.Count == 2 && changes == 1, "중복 이탈에서 추가 상실");
                passed.Add("voluntary exit loses one complete slot / duplicate exit rejected");

                // Awake 구독은 enabled와 무관하게 유지된다. 반복 토글은 추가 구독하지 않는다.
                binding.enabled = false;
                player.EnterBody(body);
                Check(player.LeaveBody(BodyLeaveReason.Collapse), "붕괴 이탈 실패");
                Check(inventory.Count == 1 && changes == 2, "비활성 중 확정된 붕괴를 놓침");
                binding.enabled = true;
                binding.enabled = false;
                binding.enabled = true;
                player.EnterBody(body);
                Check(player.LeaveBody(BodyLeaveReason.Collapse), "재활성 후 붕괴 이탈 실패");
                Check(inventory.Count == 0 && changes == 3, "재활성으로 중복 구독/상실 발생");
                passed.Add("disabled binding handles committed exit / re-enable does not duplicate");

                var random = UnityEngine.Random.state;
                player.EnterBody(body);
                Check(player.LeaveBody(BodyLeaveReason.Voluntary), "빈 상태 이탈 실패");
                Check(changes == 3 && JsonUtility.ToJson(random) == JsonUtility.ToJson(UnityEngine.Random.state),
                    "빈 인벤토리에서 알림 또는 난수 소비");
                passed.Add("empty inventory skips notification and randomness");

                Check(inventory.TryStore((SkillDefinition)assets[1], 1, out _), "재획득 실패");
                changes = 0;
                player.EnterBody(body);
                Check(player.TakeDamage(body.MaxHp), "치명 피해 거부");
                Check(player.Form == PlayerForm.Soul && !player.IsGameOverRequested
                    && inventory.Count == 0 && changes == 1, "HP 0은 영혼 복귀와 스킬 상실 1회여야 함(#620)");
                Check(!player.LeaveBody(BodyLeaveReason.Collapse), "사망 후 이탈 허용");
                passed.Add("HP zero returns to soul and loses exactly one skill; later body exit rejected");

                player.ResetForNewRun();
                inventory.ResetInventory();
                Check(inventory.Count == 0, "D의 명시적 초기화 실패");
                Check(inventory.TryStore((SkillDefinition)assets[2], 1, out _), "새 런 획득 실패");
                changes = 0;
                player.EnterBody(body);
                Check(player.LeaveBody(BodyLeaveReason.Voluntary)
                    && inventory.Count == 0 && changes == 1, "새 런 상실 연결 실패");
                passed.Add("explicit inventory reset / next run binding remains valid");

                Check(inventory.TryStore((SkillDefinition)assets[1], 1, out _), "파괴 검사 저장 실패");
                Call(binding, "OnDestroy");
                UnityEngine.Object.DestroyImmediate(binding);
                changes = 0;
                player.EnterBody(body);
                Check(player.LeaveBody(BodyLeaveReason.Voluntary)
                    && inventory.Count == 1 && changes == 0, "파괴 후 구독 잔존");
                passed.Add("destroy detaches event subscription");

                return "Player skill loss binding: " + passed.Count + " checks PASS\n" + string.Join("\n", passed);
            }
            finally
            {
                if (binding != null) Call(binding, "OnDestroy");
                if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
                foreach (var asset in assets) UnityEngine.Object.DestroyImmediate(asset);
                EditorSceneManager.ClosePreviewScene(preview);
                Time.timeScale = previousScale;
                UnityEngine.Random.state = previousRandom;
            }
        }

        private static void Call(object target, string method)
            => target.GetType().GetMethod(method, Private).Invoke(target, null);

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
