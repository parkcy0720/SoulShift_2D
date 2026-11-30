#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>빙의할 때마다 현재 HP +5(#450): 히트스톱이 끝난 뒤 회복, 최대 HP 초과 없음, 새 판 시작 시 취소. 실제 Main으로 확인한다.</summary>
    public class PossessionHealPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name));
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetProperty(name, Flags).GetValue(obj);

        private Component flow, player, possession, hitStop, heal;

        private IEnumerator LoadMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Source("Core.GameFlow");
            player = Source("Player.PlayerStateController");
            possession = Source("Player.PossessionSystem");
            hitStop = Source("Core.PossessionHitStop");
            heal = Source("Core.PossessionHeal");
            Assert.That(heal, Is.Not.Null, "Main의 Player에 빙의 회복이 있다.");
            Assert.That(heal.gameObject, Is.SameAs(possession.gameObject));
            Call(flow, "StartGame");
            yield return null;
            var knight = AssetDatabase.FindAssets("t:BodyDefinition").Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .First(b => (string)b.GetType().GetProperty("Id").GetValue(b) == "knight");
            Assert.That(Call(player, "EnterBody", knight), Is.EqualTo(true));
            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            if (flow != null)
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            flow = null;
            Time.timeScale = 1f;
        }

        private float Hp => Get<float>(player, "CurrentHp");
        private float MaxHp => Get<float>(player, "MaxHp");

        // 실제 빙의 성공 이벤트 구독자 중 히트스톱과 회복만 순서대로 부른다(히트스톱이 먼저 시간을 멈추는 가장 불리한 순서).
        private void RaisePossessed()
        {
            var raised = (MulticastDelegate)possession.GetType().GetField("Possessed", Flags).GetValue(possession);
            var kind = Enum.ToObject(Find("Player.PossessionKind"), 0);
            foreach (var target in new[] { hitStop, heal })
                raised.GetInvocationList().First(d => ReferenceEquals(d.Target, target)).DynamicInvoke(null, kind);
        }

        [UnityTest]
        public IEnumerator Main_PossessionHealsFiveAfterHitStopWithoutExceedingMax()
        {
            yield return LoadMain();
            Assert.That(Call(player, "TakeDamage", 20f), Is.EqualTo(true));
            var before = Hp;
            var max = MaxHp;

            RaisePossessed();
            Assert.That(Time.timeScale, Is.Zero, "히트스톱 중이다.");
            Assert.That(Hp, Is.EqualTo(before), "시간이 멈춘 동안은 아직 회복하지 않는다.");
            Assert.That(Get<float>(heal, "PendingHeal"), Is.EqualTo(5f));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Hp, Is.EqualTo(before + 5f), "히트스톱이 끝나면 현재 HP가 5 오른다.");
            Assert.That(MaxHp, Is.EqualTo(max), "최대 HP는 그대로다.");
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero);

            // 최대 HP 바로 아래에서는 최대 HP까지만 오른다.
            Call(player, "Heal", max);
            Assert.That(Call(player, "TakeDamage", 2f), Is.EqualTo(true));
            RaisePossessed();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Hp, Is.EqualTo(max), "회복 후 HP는 최대 HP를 넘지 않는다.");
        }

        [UnityTest]
        public IEnumerator Main_PendingHealIsCancelledByNewRun()
        {
            yield return LoadMain();
            Assert.That(Call(player, "TakeDamage", 20f), Is.EqualTo(true));
            RaisePossessed();
            Assert.That(Get<float>(heal, "PendingHeal"), Is.EqualTo(5f));
            // 히트스톱 중에 게임 오버가 나면 PLAY가 아니라 회복하지 않고 기다린다.
            Assert.That(Call(flow, "GameOver"), Is.EqualTo(true));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Get<float>(heal, "PendingHeal"), Is.EqualTo(5f), "결과 화면에서는 회복하지 않는다.");
            // 다시 시작(새 판)하면 대기 중이던 회복은 사라진다.
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero, "새 판에서 회복이 취소된다.");
            Assert.That(Get<object>(player, "Form").ToString(), Is.EqualTo("Soul"));
            yield return null;
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero);
        }

        // ---------------------------------------------------------------- 실제 E 빙의 통합(#451 리뷰)

        private const string CorpsePrefab = "Assets/_Project/Prefabs/Player/PlayerTestCorpse.prefab";
        private static ScriptableObject BodyAsset(string name) => AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_" + name + ".asset");

        private IEnumerator LoadMainSoul()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Source("Core.GameFlow");
            player = Source("Player.PlayerStateController");
            possession = Source("Player.PossessionSystem");
            hitStop = Source("Core.PossessionHitStop");
            heal = Source("Core.PossessionHeal");
            Call(flow, "StartGame");
            yield return null;
        }

        // 플레이어 오른쪽 1유닛에 시체를 두고 가상 키보드의 빙의 키(기본 Space, #619)를 눌러 실제 입력 경로(Possess Action → HandleInteract)로 빙의한다.
        // 빙의 연출(히트스톱 포함)과 몸이 일어나는 장면이 끝나 스킬 선택 창이 열리면 첫 카드를 골라 닫는다.
        private IEnumerator PossessWithKey(string bodyName)
        {
            var corpse = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CorpsePrefab),
                player.transform.position + Vector3.right, Quaternion.identity);
            Call(corpse.GetComponent(Find("Player.PlayerTestCorpse")), "SetBody", BodyAsset(bodyName));
            Physics2D.SyncTransforms();

            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>("HealVirtualKB");
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }

            var current = Get<ScriptableObject>(player, "CurrentBody");
            Assert.That(current, Is.SameAs(BodyAsset(bodyName)), "빙의 키로 시체에 빙의했다.");

            var binding = possession.GetComponent(Find("SkillsIntegration.PlayerSkillSelectionBinding"));
            var session = Get<object>(binding, "Session");
            var deadline = Time.realtimeSinceStartup + 6f;
            while (Get<object>(session, "State").ToString() != "Choosing" && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Get<object>(session, "State").ToString(), Is.EqualTo("Choosing"), "빙의 연출이 끝나면 스킬 선택 창이 열린다.");
            Assert.That(Call(flow, "IsPausedFor", Enum.Parse(Find("Core.PauseReason"), "Selection")), Is.EqualTo(true));

            var args = new object[] { Get<long>(session, "SessionId"), 0, null, -1 };
            Assert.That(session.GetType().GetMethod("TrySelect").Invoke(session, args), Is.EqualTo(true));
            yield return null;
            yield return null;
            Assert.That(Get<object>(flow, "State").ToString(), Is.EqualTo("Play"), "고르면 선택 창이 닫히고 다시 진행한다.");
        }

        [UnityTest]
        public IEnumerator Main_RealBodyToBodyPossessionWithKey_HealsFiveOnceThroughHitStopAndSelection()
        {
            yield return LoadMainSoul();
            Assert.That(Call(player, "EnterBody", BodyAsset("Mage")), Is.EqualTo(true));
            yield return null;
            Assert.That(Call(player, "TakeDamage", 30f), Is.EqualTo(true));

            // 직접 전환의 시작 HP는 이전 HP 비율을 유지한다(A 규칙). 같은 계산으로 기대값을 구하고 +5(최대 HP 상한)를 더한다.
            var warrior = BodyAsset("Warrior");
            var warriorMax = (float)warrior.GetType().GetProperty("MaxHp").GetValue(warrior);
            var resolveMax = player.GetType().GetMethod("ResolveMaxHp", Flags);
            if (resolveMax != null) warriorMax = (float)resolveMax.Invoke(player, new object[] { warrior });
            var entry = (float)player.GetType().GetMethod("ResolveEntryHp", Flags).Invoke(player, new object[] { warriorMax });
            var expected = Mathf.Min(warriorMax, entry + 5f);
            Assert.That(expected, Is.GreaterThan(entry), "이 조건에서는 회복이 눈에 보여야 한다.");

            yield return PossessWithKey("Warrior");
            Assert.That(Hp, Is.EqualTo(expected), "빙의 → 히트스톱 → 스킬 선택을 거친 뒤 HP는 시작 HP + 5다.");
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero);
            yield return new WaitForSeconds(0.3f);
            Assert.That(Hp, Is.EqualTo(expected), "회복은 한 번만 들어간다.");
        }

        [UnityTest]
        public IEnumerator Main_RealSoulToBodyPossessionAtFullHp_LeavesNoPendingHeal()
        {
            yield return LoadMainSoul();
            Assert.That(Get<object>(player, "Form").ToString(), Is.EqualTo("Soul"));

            yield return PossessWithKey("Warrior");
            Assert.That(Hp, Is.EqualTo(MaxHp), "영혼→육체 빙의는 가득 찬 HP로 시작한다.");
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero, "만피라 더할 것이 없고 대기 회복도 남지 않는다.");
            yield return new WaitForSeconds(0.3f);
            Assert.That(Hp, Is.EqualTo(MaxHp));
            Assert.That(Get<float>(heal, "PendingHeal"), Is.Zero);
        }
    }
}
#endif
