#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // 회복 버섯(#561): 실제 Player·GameFlow·MapBounds와 실제 버섯 프리팹·체력 물약 정의로 확인한다.
    public sealed class HealMushroomFieldTests
    {
        private const string MushroomPath = "Assets/_Project/Prefabs/Map/Props/orange_mushrooms.prefab";
        private const string PotionPath = "Assets/_Project/Data/Drops/Drop_Potion.asset";
        private const string BodyPath = "Assets/_Project/Data/Enemies/Body_Warrior.asset";
        private static readonly Rect World = new Rect(400f, 400f, 200f, 200f);
        private static readonly Rect Playable = new Rect(410f, 410f, 180f, 180f);

        private readonly List<GameObject> objects = new List<GameObject>();
        private Component flow, player, field;
        private GameObject owner;
        private DropDefinition potion;
        private float previousScale;

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            Time.timeScale = 1f;
            foreach (var stale in Object.FindObjectsByType(GameType("SoulShift.Core.GameFlow"), FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.DestroyImmediate(((Component)stale).gameObject);
            flow = New("MushroomFlow").AddComponent(GameType("SoulShift.Core.GameFlow"));
            var boundsObject = New("MushroomBounds");
            var bounds = boundsObject.AddComponent(GameType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { World, Playable });

            owner = New("MushroomPlayer");
            owner.transform.position = new Vector3(Playable.center.x, Playable.center.y, 0f);
            LogAssert.Expect(LogType.Error, "MushroomPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            var source = owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerDropCollectionSource"));
            Set(source, "gameFlow", flow);
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            var receiver = owner.AddComponent(GameType("SoulShift.Player.PlayerPotionReceiver"));
            potion = AssetDatabase.LoadAssetAtPath<DropDefinition>(PotionPath);
            Assert.That(potion, Is.Not.Null);

            var fieldObject = New("MushroomField");
            fieldObject.SetActive(false);
            field = fieldObject.AddComponent(GameType("SoulShift.SkillsIntegration.HealMushroomField"));
            Set(field, "mushroomPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MushroomPath));
            Set(field, "healing", potion);
            Set(field, "respawnSeconds", 0.3f);
            Set(field, "retrySeconds", 0.2f);
            Set(field, "gameFlow", flow);
            Set(field, "mapBounds", bounds);
            Set(field, "potionReceiver", receiver);
            Set(field, "collectionSource", source);
            fieldObject.SetActive(true);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = previousScale;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator NewRun_PlacesTwentyInsidePlayableArea_SpacedApart_WithExistingMushroomImage()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            var positions = Positions();
            var spacing = (float)Get(field, "minSpacing");
            for (var i = 0; i < positions.Count; i++)
            {
                Assert.That(Playable.Contains(positions[i]), Is.True, "이동 가능 영역 안: " + positions[i]);
                for (var j = i + 1; j < positions.Count; j++)
                    Assert.That(Vector2.Distance(positions[i], positions[j]), Is.GreaterThanOrEqualTo(spacing - 0.001f));
            }

            var original = AssetDatabase.LoadAssetAtPath<GameObject>(MushroomPath).GetComponentInChildren<SpriteRenderer>(true).sprite;
            foreach (var mushroom in Mushrooms())
                Assert.That(mushroom.GetComponentInChildren<SpriteRenderer>(true).sprite, Is.SameAs(original), "기존 버섯 이미지를 쓴다(신규 에셋 없음)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Touching_Heals_RemovesMushroom_ThenRespawnsAfterTimer_AndNeverExceedsTwenty()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            EnterDamagedBody();
            var hpBefore = Hp();
            var target = Positions()[0];
            owner.transform.position = new Vector3(target.x, target.y, 0f);

            yield return WaitUntil(() => Live == 19, 2f, "닿아서 먹음");
            Assert.That(Hp() - hpBefore, Is.EqualTo(potion.Amount).Within(0.001f), "회복량 = 기존 체력 물약");
            Assert.That(Waiting, Is.EqualTo(1));
            Assert.That(Live + Waiting, Is.LessThanOrEqualTo(20));

            owner.transform.position = new Vector3(Playable.center.x, Playable.center.y, 0f);
            var end = Time.realtimeSinceStartup + 3f;
            while (Live < 20 && Time.realtimeSinceStartup < end)
            {
                Assert.That(Live + Waiting, Is.LessThanOrEqualTo(20), "동시 최대 20개");
                yield return null;
            }

            Assert.That(Live, Is.EqualTo(20), "타이머 뒤 한 개가 다시 놓인다");
            Assert.That(Waiting, Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator NoMagnet_AndNotConsumedAtFullHpOrAsSoul()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            var before = Positions();
            var target = before[0];

            // 영혼 상태: 위에 서 있어도 먹지 않는다.
            owner.transform.position = new Vector3(target.x, target.y, 0f);
            yield return Frames(5);
            Assert.That(Live, Is.EqualTo(20), "영혼은 소비하지 않는다");

            // 최대 HP인 육체: 먹지 않는다.
            Assert.That((bool)Call(player, "EnterBody", Load<ScriptableObject>(BodyPath)), Is.True);
            yield return Frames(5);
            Assert.That(Live, Is.EqualTo(20), "만피면 소비하지 않는다");

            // 다친 육체라도 가까이 있을 뿐 닿지 않으면 끌려오지도 먹히지도 않는다(자석 없음).
            DamageBody();
            owner.transform.position = new Vector3(target.x + 2f, target.y, 0f);
            yield return Frames(10);
            Assert.That(Live, Is.EqualTo(20));
            var after = Positions();
            Assert.That(after.Select(p => (p.x, p.y)).ToArray(), Is.EquivalentTo(before.Select(p => (p.x, p.y)).ToArray()), "버섯은 움직이지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesRespawnTimer_AndBlocksPickup()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            EnterDamagedBody();
            var target = Positions()[0];
            owner.transform.position = new Vector3(target.x, target.y, 0f);
            yield return WaitUntil(() => Live == 19, 2f, "닿아서 먹음");
            owner.transform.position = new Vector3(Playable.center.x, Playable.center.y, 0f);

            var menu = Enum.Parse(GameType("SoulShift.Core.PauseReason"), "Menu");
            Assert.That((bool)Call(flow, "Pause", menu), Is.True);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(Live, Is.EqualTo(19), "일시정지 중에는 재생성 타이머가 멈춘다");
            Assert.That(Waiting, Is.EqualTo(1));

            Assert.That((bool)Call(flow, "Resume", menu), Is.True);
            yield return WaitUntil(() => Live == 20, 3f, "재개 뒤 재생성");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Restart_ClearsOldMushroomsAndPlacesTwentyNew()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            EnterDamagedBody();
            var target = Positions()[0];
            owner.transform.position = new Vector3(target.x, target.y, 0f);
            yield return WaitUntil(() => Waiting == 1, 2f, "하나 먹음");
            var old = Mushrooms();

            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            yield return WaitUntil(() => Live == 20 && Waiting == 0, 3f, "재시작 뒤 새로 20개");
            foreach (var mushroom in old) Assert.That(mushroom == null, Is.True, "이전 런의 버섯은 지워진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BlockedByObstacles_PlacesNothingThenRetriesWhenFree()
        {
            yield return WaitUntil(() => Live == 20, 3f, "20개 배치");
            // 새 런에서 이동 가능 영역 전체를 Obstacle 콜라이더로 덮으면 어디에도 놓을 수 없다.
            var blocker = New("MushroomBlocker");
            blocker.layer = LayerMask.NameToLayer("Obstacle");
            blocker.transform.position = Playable.center;
            blocker.AddComponent<BoxCollider2D>().size = Playable.size;
            Physics2D.SyncTransforms();
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            yield return Frames(30);
            Assert.That(Live, Is.Zero, "막는 소품 위에는 놓지 않는다");

            Object.DestroyImmediate(blocker);
            Physics2D.SyncTransforms();
            yield return WaitUntil(() => Live == 20, 4f, "자리가 생기면 다시 시도해 20개");
        }

        // ---- 도우미 ----

        private int Live => (int)Get(field, "LiveCount");
        private int Waiting => (int)Get(field, "WaitingCount");
        private List<Vector2> Positions() => (List<Vector2>)field.GetType().GetMethod("Positions").Invoke(field, null);

        private List<GameObject> Mushrooms()
        {
            var container = field.transform.Find("HealMushrooms");
            return container == null ? new List<GameObject>()
                : container.Cast<Transform>().Select(t => t.gameObject).ToList();
        }

        private float Hp() => (float)Get(player, "CurrentHp");

        private void EnterDamagedBody()
        {
            Assert.That((bool)Call(player, "EnterBody", Load<ScriptableObject>(BodyPath)), Is.True);
            DamageBody();
        }

        private void DamageBody()
        {
            var damage = player.GetType().GetMethod("TakeDamage", new[] { typeof(float) });
            Assert.That((bool)damage.Invoke(player, new object[] { 20f }), Is.True);
            Assert.That(Hp(), Is.LessThan((float)Get(player, "MaxHp")));
        }

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            var end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과: " + message);
                yield return null;
            }
        }

        private GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object Get(object target, string member)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var property = target.GetType().GetProperty(member, any);
            return property != null ? property.GetValue(target) : target.GetType().GetField(member, any).GetValue(target);
        }

        private static object Call(object target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).Where(m => m.Name == method))
                if (candidate.GetParameters().Length == args.Length) return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }
    }
}
#endif
