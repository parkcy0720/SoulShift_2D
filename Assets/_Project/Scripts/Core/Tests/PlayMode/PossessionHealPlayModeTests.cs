#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
    }
}
#endif
