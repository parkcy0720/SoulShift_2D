#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Bosses;
using SoulShift.EnvironmentAttacks;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// #696: 플레이어 환경 공격 폭발에 보스 환경 공격과 같은 그림이 한 번 붙는지 확인한다.
    /// 폭발은 PlayerEnvironmentAttack.Detonated 이벤트 필드를 직접 불러 흉내 낸다(피해 계산은 PlayerEnvironmentAttackPlayModeTests가 본다).
    /// Assembly-CSharp 형식(GameFlow, SoulSfx, PlayerEnvironmentAttackFeedback)은 이름으로 찾는다. 실제 Main에서 눈으로 보는 확인은 NOT_RUN이다.
    /// </summary>
    public sealed class PlayerEnvironmentAttackFeedbackPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<string> accepted = new List<string>();
        private Action<string> acceptedHandler;
        private Component flow, bank;
        private PlayerEnvironmentAttack attack;

        private static Type Core(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Type BankType => Core("SoulShift.Player.SoulSfx");
        private static Type FeedbackType => Core("SoulShift.Player.PlayerEnvironmentAttackFeedback");
        private static object Call(object target, string method, params object[] args)
            => target.GetType().GetMethods(Flags).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private int Count(string id) => accepted.Count(x => x == id);
        private GameObject Make(string name) { var go = new GameObject(name); created.Add(go); return go; }

        private void Raise(EnvironmentAttackKind kind, BossHazardShape shape, int hits = 1)
        {
            var field = typeof(PlayerEnvironmentAttack).GetField("Detonated", Flags);
            var handler = (Delegate)field.GetValue(attack);
            Assert.That(handler, Is.Not.Null, "Detonated를 구독한 곳이 없다");
            handler.DynamicInvoke(kind, shape, hits);
        }

        private static IEnumerable<Transform> Fx(string kind) =>
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t != null && t.gameObject.activeInHierarchy && t.name == "BossHazardFx_" + kind);

        private static int FxCount() =>
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t != null && t.gameObject.activeInHierarchy && t.name.StartsWith("BossHazardFx_"));

        private Component Feedback => attack.GetComponent(FeedbackType);
        private int Active => (int)FeedbackType.GetProperty("ActiveCount").GetValue(Feedback);

        private static BossHazardShape Circle(Vector2 center, float radius) => new BossHazardShape(BossHazardKind.Circle, center, Vector2.right, radius, 0f, 0f);
        private static BossHazardShape Band(Vector2 center) => new BossHazardShape(BossHazardKind.Band, center, Vector2.right, 0f, 24f, 1.5f);
        private static BossHazardShape Rift(Vector2 center) => new BossHazardShape(BossHazardKind.Rift, center, Vector2.right, 0f, 13f, 1.5f);

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            accepted.Clear();
            flow = Make("696 Flow").AddComponent(Core("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");
            bank = Make("696 Bank").AddComponent(BankType);
            acceptedHandler = id => accepted.Add(id);
            BankType.GetEvent("Accepted").AddEventHandler(null, acceptedHandler);
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            player.transform.position = new Vector3(70f, 70f);
            created.Add(player);
            attack = Make("696 Env").AddComponent<PlayerEnvironmentAttack>(); // OnEnable의 Enabled 알림으로 그림 연결이 자동으로 붙는다
        }

        [TearDown]
        public void TearDown()
        {
            if (acceptedHandler != null) BankType.GetEvent("Accepted").RemoveEventHandler(null, acceptedHandler);
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t != null && t.name.StartsWith("BossHazardFx_")) Object.DestroyImmediate(t.gameObject);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Detonation_CreatesOneFxPerShape_SizedToTheShape()
        {
            yield return null;
            Assert.That(Feedback, Is.Not.Null, "환경 공격이 켜지면 그림 연결이 자동으로 붙는다");
            var cases = new[]
            {
                (EnvironmentAttackKind.BrazierFlame, Circle(new Vector2(1f, 1f), 2f), "Circle", new Vector2(4f, 4f)),
                (EnvironmentAttackKind.WatcherBeam, Band(new Vector2(2f, 0f)), "Band", new Vector2(24f, 1.5f)),
                (EnvironmentAttackKind.SoulRift, Rift(new Vector2(2f, 0f)), "Rift", new Vector2(13f, 1.5f)),
            };
            foreach (var (kind, shape, fxKind, size) in cases)
            {
                Raise(kind, shape);
                yield return null;
                var found = Fx(fxKind).ToList();
                Assert.That(found.Count, Is.EqualTo(1), kind + " 그림은 폭발 한 번에 한 개");
                var body = found[0].GetComponentsInChildren<SpriteRenderer>().Single(r => r.name == "Body");
                Assert.That(Vector2.Distance(body.bounds.center, shape.Center), Is.LessThan(.01f), kind + " 중심");
                Assert.That(body.bounds.size.x, Is.EqualTo(size.x).Within(.01f), kind + " 가로");
                Assert.That(body.bounds.size.y, Is.EqualTo(size.y).Within(.01f), kind + " 세로");
                Assert.That(found[0].GetComponentsInChildren<Collider2D>(), Is.Empty, "그림에는 피해 판정이 없다");
                Object.DestroyImmediate(found[0].gameObject);
            }
        }

        [UnityTest]
        public IEnumerator SeveralShapesOfOneUse_EachGetOneFx_AndFinishedFxDoNotAccumulate()
        {
            yield return null;
            for (var i = 0; i < 4; i++) Raise(EnvironmentAttackKind.BrazierFlame, Circle(new Vector2(i * 3f, 0f), 2f));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(4));
            Assert.That(Active, Is.EqualTo(4));
            yield return new WaitForSecondsRealtime(.9f); // 화로 8프레임 / 16fps = 0.5초 뒤 스스로 사라진다
            yield return null;
            Assert.That(Active, Is.Zero, "끝난 그림은 목록에서도 빠진다");
            Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(1));
            Assert.That(Active, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator GameOverAndTitleAndNewRun_LeaveNoFxBehind()
        {
            yield return null;
            Raise(EnvironmentAttackKind.SoulRift, Rift(Vector2.zero));
            Raise(EnvironmentAttackKind.WatcherBeam, Band(Vector2.zero));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(2));
            Call(flow, "GameOver");
            yield return null;
            Assert.That(FxCount(), Is.Zero, "결과 화면에 남지 않는다");

            Call(flow, "BackToStart");
            yield return null;
            Call(flow, "StartGame");
            yield return null;
            Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(1), "새 런에서는 다시 그림이 생긴다");
            Call(flow, "GameOver");
            yield return null;
            Call(flow, "BackToStart");
            yield return null;
            Call(flow, "StartGame");
            yield return null;
            Assert.That(FxCount(), Is.Zero, "타이틀을 거쳐 새 런을 시작해도 남지 않는다");
        }

        [UnityTest]
        public IEnumerator NoNewFx_WhileNotPlaying_AndDisablingTheAttackClearsLeftovers()
        {
            yield return null;
            Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(1));
            attack.gameObject.SetActive(false); // 꺼지면 남은 그림도 지운다
            yield return null;
            Assert.That(FxCount(), Is.Zero);
            attack.gameObject.SetActive(true);
            Call(flow, "GameOver");
            yield return null;
            Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f));
            yield return null;
            Assert.That(FxCount(), Is.Zero, "런이 끝난 뒤에는 새 그림을 만들지 않는다");
        }

        [UnityTest]
        public IEnumerator EmptyLibrary_DoesNothingAndRaisesNoError()
        {
            yield return null;
            var empty = ScriptableObject.CreateInstance(Core("SoulShift.Player.BossHazardVfxLibrary"));
            try
            {
                FeedbackType.GetField("library", Flags).SetValue(Feedback, empty);
                Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f)); // 그림 목록이 비어 있어도 오류 로그가 없어야 한다(LogAssert 기본)
                Raise(EnvironmentAttackKind.SoulRift, Rift(Vector2.zero));
                yield return null;
                Assert.That(FxCount(), Is.Zero);
                Assert.That(Active, Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(empty);
            }
        }

        [UnityTest]
        public IEnumerator Sound_IsStillPlayedOnlyByTheExistingBindings_NotDuplicatedByTheFx()
        {
            Make("696 Bindings").AddComponent(Core("SoulShift.Player.SoulSfxBindings"));
            yield return null;
            yield return null;
            Raise(EnvironmentAttackKind.BrazierFlame, Circle(Vector2.zero, 2f));
            yield return null;
            Assert.That(FxCount(), Is.EqualTo(1), "그림은 생겼다");
            Assert.That(Count("hazard.furnace"), Is.EqualTo(1), "폭발 소리는 #637 연결의 한 번뿐");
            Assert.That(accepted.Count(x => x.StartsWith("hazard.")), Is.EqualTo(1), "그림 때문에 더해진 hazard 소리가 없다");
        }
    }
}
#endif
