#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>선택 화면 수정(#367): 열린 동안 HUD를 숨기고, 화면별 조작 키 안내를 보여 준다. 실제 Main으로 확인한다.</summary>
    public sealed class SkillSelectionScreenLayoutPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name), FindObjectsInactive.Include);
        private static T Field<T>(object c, string name) => (T)c.GetType().GetField(name, Flags).GetValue(c);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);

        [TearDown]
        public void Teardown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }

        [Test]
        public void HidesHud_OnlyWhilePausedForSelectionAndOptionOn()
        {
            var method = Find("UI.SkillSelectionRules").GetMethod("HidesHud");
            var states = Find("Core.GameState");
            bool Hides(string state, bool selection, bool option) =>
                (bool)method.Invoke(null, new[] { Enum.Parse(states, state), selection, option });
            Assert.That(Hides("Pause", true, true), Is.True);
            Assert.That(Hides("Pause", true, false), Is.False, "Inspector에서 끄면 숨기지 않는다.");
            Assert.That(Hides("Pause", false, true), Is.False, "ESC 메뉴·상점 정지에서는 HUD를 남긴다.");
            Assert.That(Hides("Play", false, true), Is.False);
        }

        [UnityTest]
        public IEnumerator Main_SelectionHidesHudAndShowsKeyGuidePerScreen()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            var player = Source("Player.PlayerStateController");
            var binding = Source("SkillsIntegration.PlayerSkillSelectionBinding");
            var hud = Source("UI.HUDController");
            var controller = Source("UI.SkillSelectionController");
            var session = (SkillSelectionSession)binding.GetType().GetProperty("Session").GetValue(binding);
            var catalog = (BodySkillCandidateCatalog)binding.GetType().GetField("catalog", Flags).GetValue(binding);
            var inventory = player.GetComponent<SkillInventory>();
            var hudPanel = Field<Component>(hud, "hudPanel");
            bool HudVisible() => (bool)hudPanel.GetType().GetProperty("IsVisible").GetValue(hudPanel);
            var guide = Field<Text>(controller, "keyGuideText");
            Assert.That(guide, Is.Not.Null, "선택 패널에 조작 키 안내 줄이 있다.");

            Call(flow, "StartGame");
            yield return null;
            Call(player, "GrantInvincibility", 999f);
            var knight = AssetDatabase.FindAssets("t:BodyDefinition").Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .First(b => (string)b.GetType().GetProperty("Id").GetValue(b) == "knight");
            Call(player, "EnterBody", knight);
            yield return null;
            Assert.That(HudVisible(), Is.True, "플레이 중에는 HUD가 보인다.");

            // 일반 선택 화면
            Assert.That(session.TryBegin("knight", catalog), Is.True);
            yield return null;
            Assert.That(HudVisible(), Is.False, "선택 화면이 열린 동안 HUD를 숨긴다.");
            var rerollButton = Field<Button>(controller, "rerollButton");
            var rerollShown = rerollButton != null && rerollButton.gameObject.activeInHierarchy;
            Assert.That(guide.text, Is.EqualTo(Field<string>(controller, rerollShown ? "chooseRerollKeyGuide" : "chooseKeyGuide"))); // 리롤 버튼이 보이면 R 키 안내(#766)
            Assert.That(guide.text, Does.Contain("Enter"));

            // 고르면 닫히고 HUD가 다시 보인다.
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.True);
            yield return null;
            Assert.That(Call(flow, "IsPausedFor", Enum.Parse(Find("Core.PauseReason"), "Selection")), Is.EqualTo(false));
            Assert.That(HudVisible(), Is.True, "선택이 끝나면 HUD가 다시 보인다.");

            // 교체 화면: 다른 스킬로 10칸을 채운 뒤 새 스킬을 고른다.
            catalog.GetCandidates("knight", out var mine);
            var others = AssetDatabase.FindAssets("t:SkillDefinition").Select(g => AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null && !mine.Contains(s)).ToList();
            inventory.ResetInventory();
            foreach (var skill in others)
            {
                if (inventory.Count >= SkillInventory.Capacity) break;
                inventory.TryStore(skill, 1, out _);
            }
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity));
            Assert.That(session.TryBegin("knight", catalog), Is.True);
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.True);
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(guide.text, Is.EqualTo(Field<string>(controller, "replaceKeyGuide")));
            Assert.That(guide.text, Does.Contain("Esc"));
            Assert.That(HudVisible(), Is.False);
            Assert.That(session.TryCancelReplacement(session.SessionId), Is.True);
            yield return null;
            Assert.That(HudVisible(), Is.True, "교체를 취소해도 HUD가 다시 보인다.");

            // 코인 선택지: 후보를 모두 최대 레벨로.
            inventory.ResetInventory();
            foreach (var skill in mine) inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            Assert.That(session.TryBegin("knight", catalog), Is.True);
            yield return null;
            Assert.That(session.HasCoinReward, Is.True);
            Assert.That(guide.text, Is.EqualTo(Field<string>(controller, "coinKeyGuide")));
            Assert.That(HudVisible(), Is.False);
        }
    }
}
#endif
