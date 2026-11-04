#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 충돌체를 보이는 몸에 맞춘 결과(#247, 임시값)를 실제 Boss_Mid1·Mid2·Final 프리팹으로 확인한다.
    /// 충돌체/몸통 비율, 충돌체에 막힌 플레이어가 AttackRange 안에서 접촉 피해를 받는지, 돌진 판정 폭 = 예고 폭, 돌진의 맵 경계 종료,
    /// 생성 시 벽에 끼지 않는지, 플레이어 공격 질의가 보스를 찾는지를 본다. Core·Player 타입은 리플렉션으로 쓴다.
    /// </summary>
    public sealed class BossColliderPlayModeTests
    {
        private const string Folder = "Assets/_Project/Prefabs/Bosses/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Names = { "Boss_Mid1", "Boss_Mid2", "Boss_Final" };

        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(actor.gameObject);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t != null && (t.name == "BossPatternTelegraph" || t.name == "DummyTarget")) Object.DestroyImmediate(t.gameObject);
            }
        }

        private T Track<T>(T obj) where T : Object { created.Add(obj); return obj; }

        private static IEnumerable<string> BossNames => Names;

        // ---- 보이는 몸통 측정(Idle 4방향 불투명 영역 높이·폭의 평균 지름) ----

        private static float VisibleBodyDiameter(GameObject instance)
        {
            var renderer = instance.GetComponentInChildren<SpriteRenderer>();
            var animator = renderer.GetComponent<Animator>();
            var scale = renderer.transform.lossyScale;
            float widthSum = 0f, heightSum = 0f;
            var dirs = new[] { "S", "E", "N", "W" };
            foreach (var dir in dirs)
            {
                animator.Play("Idle_" + dir, 0, 0f);
                animator.Update(0f);
                var sprite = renderer.sprite;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture)));
                var r = sprite.rect;
                int w = (int)r.width, h = (int)r.height;
                var pixels = tex.GetPixels((int)r.x, (int)r.y, w, h);
                int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (pixels[y * w + x].a >= 0.5f)
                        {
                            minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                            minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                        }

                Object.DestroyImmediate(tex);
                widthSum += (maxX - minX + 1) / sprite.pixelsPerUnit * scale.x;
                heightSum += (maxY - minY + 1) / sprite.pixelsPerUnit * scale.y;
            }

            return (widthSum / dirs.Length + heightSum / dirs.Length) * 0.5f;
        }

        private GameObject SpawnStatic(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            Assert.That(prefab, Is.Not.Null, name);
            var go = Track(Object.Instantiate(prefab, new Vector3(500f, 500f, 0f), Quaternion.identity));
            foreach (var b in go.GetComponents<MonoBehaviour>())
            {
                if (b != null && !(b is EnemyHealth) && !(b is EnemyLifecycle2D) && !(b is EnemyCorpse) && !(b is EnemyStatusEffects)) b.enabled = false;
            }

            Physics2D.SyncTransforms();
            return go;
        }

        [UnityTest]
        public IEnumerator Collider_IsAbout70PercentOfVisibleBody([ValueSource(nameof(BossNames))] string name)
        {
            var go = SpawnStatic(name);
            yield return null;
            var collider = go.GetComponent<Collider2D>();
            var size = Mathf.Max(collider.bounds.size.x, collider.bounds.size.y);
            var body = VisibleBodyDiameter(go);
            var ratio = size / body;
            Debug.Log($"[BossCollider] {name} collider={size:F2} visibleBody={body:F2} ratio={ratio:F2}");
            Assert.That(ratio, Is.InRange(0.62f, 0.78f), name + " 충돌체/몸통 비율(목표 약 0.7)");
            Assert.That(collider.bounds.center.x - go.transform.position.x, Is.EqualTo(0f).Within(0.05f), "충돌체는 몸 중심에 둔다");
        }

        // ---- 충돌체에 막힌 플레이어가 AttackRange 안에서 접촉 피해를 받는다 ----

        private static Type CoreType(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        private Component flow;

        private GameObject SpawnPlayer(Vector2 position, out Component state)
        {
            var player = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"), position, Quaternion.identity));
            var movement = player.GetComponents<Behaviour>().FirstOrDefault(c => c.GetType().Name == "PlayerMovement");
            if (movement != null) movement.enabled = false;
            state = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.IsTrue((bool)state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        public static IEnumerable<string> ContactCases => new[]
        {
            "Boss_Mid1|E", "Boss_Mid1|NE", "Boss_Mid2|E", "Boss_Mid2|NE", "Boss_Final|E", "Boss_Final|NE", "Boss_Final|N"
        };

        [UnityTest]
        public IEnumerator PlayerBlockedByCollider_StillGetsHitWithinAttackRange([ValueSource(nameof(ContactCases))] string spec)
        {
            var parts = spec.Split('|');
            var name = parts[0];
            var direction = parts[1] == "E" ? Vector2.right : parts[1] == "N" ? Vector2.up : new Vector2(1f, 1f).normalized;
            var flowObject = Track(new GameObject("ContactFlow"));
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);

            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin + direction * 7f, out var state);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            var boss = Track(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab"), origin, Quaternion.identity));
            Assert.IsTrue(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, player.transform));
            // 돌진·충격파 패턴이 접촉 판정을 가리지 않게 끈다(접촉·기본 공격만 본다).
            foreach (var b in boss.GetComponents<MonoBehaviour>()) if (b.GetType().Name == "BossPatternController") b.enabled = false;
            Physics2D.SyncTransforms();

            float hp0 = (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
            float end = Time.realtimeSinceStartup + 25f;
            var brain = boss.GetComponent<EnemyBrain2D>();
            float minDistance = float.MaxValue;
            while (Time.realtimeSinceStartup < end)
            {
                minDistance = Mathf.Min(minDistance, Vector2.Distance(boss.transform.position, player.transform.position));
                if ((float)state.GetType().GetProperty("CurrentHp").GetValue(state) < hp0) break;
                yield return null;
            }

            float hp1 = (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
            Debug.Log($"[BossCollider] {name} {parts[1]} 최소 중심 거리={minDistance:F2} AttackRange={definition.Enemy.AttackRange:F2} HP {hp0}->{hp1}");
            Assert.That(hp1, Is.LessThan(hp0), name + " " + parts[1] + ": 충돌체에 막혀도 사거리 안에서 접촉 피해가 들어와야 한다");
            Assert.That(brain.State == EnemyAiState.Attacking || brain.State == EnemyAiState.Chasing, Is.True);
        }

        // ---- 돌진: 판정 폭 = 예고 폭, 맵 경계에서 충돌체 크기까지 고려해 종료 ----

        private sealed class Charger
        {
            public GameObject Object;
            public Component Controller;
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        private Charger SpawnCharger(Vector2 position, Vector2 targetPosition, Rect? playable)
        {
            if (playable.HasValue)
            {
                var boundsObject = Track(new GameObject("ChargeBounds"));
                var bounds = boundsObject.AddComponent(CoreType("SoulShift.Core.MapBounds"));
                bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(-200f, -200f, 400f, 400f), playable.Value });
            }

            var target = new GameObject("DummyTarget") { transform = { position = targetPosition } }.transform;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Boss_Final.prefab");
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_Final.asset");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            Assert.IsTrue(instance.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target));
            foreach (var b in instance.GetComponents<MonoBehaviour>())
            {
                if (b.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") b.enabled = false;
            }

            var controller = instance.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            SetField(controller, "patternOrder", new[] { BossPatternKind.Charge });
            SetField(controller, "cooldownSeconds", 0.2f);
            SetField(controller, "chargeTelegraphSeconds", 0.3f);
            controller.GetType().GetMethod("Awake", Any).Invoke(controller, null);
            var charger = new Charger { Object = instance, Controller = controller };
            controller.GetType().GetEvent("PatternFinished").AddEventHandler(controller, (Action<BossPatternKind>)(k => charger.Finished.Add(k)));
            return charger;
        }

        private static void SetField(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        [UnityTest]
        public IEnumerator Charge_TelegraphWidth_EqualsColliderWidth_AcrossDirections()
        {
            var charger = SpawnCharger(new Vector2(0f, 60f), new Vector2(300f, 60f), null);
            Physics2D.SyncTransforms();
            yield return null;
            var collider = charger.Object.GetComponent<Collider2D>();
            var size = collider.bounds.size;
            var width = charger.Controller.GetType().GetMethod("ChargeWidth");

            // 동쪽 돌진: 수직 폭 = 충돌체 높이. 돌진 중 판정이 충돌체 겹침이라 이 폭이 곧 판정 폭이다.
            SetField(charger.Controller, "chargeDirection", Vector2.right);
            Assert.That((float)width.Invoke(charger.Controller, null), Is.EqualTo(size.y).Within(0.01f));
            SetField(charger.Controller, "chargeDirection", Vector2.up);
            Assert.That((float)width.Invoke(charger.Controller, null), Is.EqualTo(size.x).Within(0.01f));
            var diagonal = new Vector2(0.6f, 0.8f);
            SetField(charger.Controller, "chargeDirection", diagonal);
            Assert.That((float)width.Invoke(charger.Controller, null), Is.EqualTo(0.8f * size.x + 0.6f * size.y).Within(0.01f));
            Assert.That(size.y, Is.GreaterThan(2.5f), "예고 폭(기존 2)보다 충돌체가 넓다: 예고가 충돌체 폭을 따라간다");
        }

        // 맵 20×20(x -10~10, y 50~70) 안에서 벽을 따라 여러 각도로 돌진한다. 시작 위치는 충돌체(반폭 2.0)가 경계 안쪽 0.05에 붙어 있다.
        // 형식: 이름|시작 x|시작 y|방향 x|방향 y
        public static IEnumerable<string> WallCases => new[]
        {
            "동쪽 벽|6|60|1|0",
            "서쪽 벽|-6|60|-1|0",
            "윗벽 얕은 각도|-5|67.95|0.995|0.1",
            "아랫벽 얕은 각도|-5|52.05|0.995|-0.1",
            "오른쪽 벽 얕은 각도|7.95|55|0.1|0.995",
            "왼쪽 벽 얕은 각도|-7.95|55|-0.1|0.995",
            "윗벽 서쪽 얕은 각도|5|67.95|-0.995|0.1",
            "북동 대각선|6|66|0.7071|0.7071",
            "남서 대각선|-6|54|-0.7071|-0.7071",
        };

        [UnityTest]
        public IEnumerator Charge_NeverPutsAnyColliderFaceOutsideMap_AlongWallsAndAtShallowAngles([ValueSource(nameof(WallCases))] string spec)
        {
            var p = spec.Split('|');
            var start = new Vector2(float.Parse(p[1]), float.Parse(p[2]));
            var dir = new Vector2(float.Parse(p[3]), float.Parse(p[4])).normalized;
            var area = new Rect(-10f, 50f, 20f, 20f);
            var charger = SpawnCharger(start, start + dir * 300f, area);
            yield return null;
            var collider = charger.Object.GetComponent<Collider2D>();

            float worst = 0f, end = Time.realtimeSinceStartup + 6f;
            while (charger.Finished.Count == 0 && Time.realtimeSinceStartup < end)
            {
                var b = collider.bounds;
                worst = Mathf.Max(worst, area.xMin - b.min.x, b.max.x - area.xMax, area.yMin - b.min.y, b.max.y - area.yMax);
                yield return null;
            }

            var f = collider.bounds;
            worst = Mathf.Max(worst, area.xMin - f.min.x, f.max.x - area.xMax, f.min.y < area.yMin ? area.yMin - f.min.y : 0f, f.max.y - area.yMax);
            Debug.Log($"[BossCollider] {p[0]} 돌진 후 경계 초과 최대 {worst:F3}");
            Assert.That(charger.Finished, Does.Contain(BossPatternKind.Charge), p[0] + ": 돌진이 끝났다");
            Assert.That(worst, Is.LessThanOrEqualTo(0.05f), p[0] + ": 충돌체 어느 면도 경계를 넘지 않는다(최대 초과 " + worst.ToString("F2") + ")");
        }

        [UnityTest]
        public IEnumerator Charge_StillTravelsWhenThereIsRoom()
        {
            // 경계에서 멀면 막히지 않고 실제로 앞으로 간다(검사가 너무 일찍 끝내지 않는다).
            var area = new Rect(-50f, 50f, 100f, 20f);
            var charger = SpawnCharger(new Vector2(-20f, 60f), new Vector2(300f, 60f), area);
            yield return null;
            float end = Time.realtimeSinceStartup + 6f;
            while (charger.Finished.Count == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(charger.Object.transform.position.x, Is.GreaterThan(-20f + 3f), "돌진이 실제로 앞으로 갔다");
        }

        // ---- 생성: 충돌체가 큰 보스가 벽에 끼지 않는다 ----

        [Test]
        public void BodyRadius_CoversTheColliderForAllBosses([ValueSource(nameof(BossNames))] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var radius = (float)CoreType("SoulShift.Bosses.BossDirector").GetMethod("BodyRadius").Invoke(null, new object[] { prefab });
            var box = prefab.GetComponent<BoxCollider2D>();
            var scale = prefab.transform.lossyScale;
            var half = new Vector2(box.size.x * scale.x, box.size.y * scale.y) * 0.5f;
            Assert.That(radius, Is.GreaterThanOrEqualTo(half.magnitude - 0.001f), "상자 충돌체를 감싸는 원");
            Assert.That(radius, Is.GreaterThan(1.5f), name + ": 기존 여유 반경(1.5)보다 커져 clearance가 의미를 가진다");
        }

        [UnityTest]
        public IEnumerator Spawn_NeverOverlapsWall_EvenWithSmallInspectorClearance()
        {
            var flowObject = Track(new GameObject("SpawnFlow"));
            var flowComponent = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            var clockObject = Track(new GameObject("SpawnClock"));
            clockObject.SetActive(false);
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            SetField(clock, "gameFlow", flowComponent);
            clockObject.SetActive(true);

            var wall = Track(new GameObject("Spawn wall"));
            wall.layer = LayerMask.NameToLayer("Obstacle");
            wall.transform.position = new Vector2(10f, 0f);
            var wallCollider = wall.AddComponent<BoxCollider2D>();
            wallCollider.size = new Vector2(0.5f, 60f);

            var target = Track(new GameObject("Spawn target")).transform;
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_Final.asset");
            var directorObject = Track(new GameObject("SpawnDirector"));
            directorObject.SetActive(false);
            var directorComponent = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            SetField(directorComponent, "gameFlow", flowComponent);
            SetField(directorComponent, "runClock", clock);
            SetField(directorComponent, "bosses", new[] { definition });
            SetField(directorComponent, "target", target);
            SetField(directorComponent, "spawnDistance", 10f);
            SetField(directorComponent, "clearanceRadius", 0.1f); // 인스펙터 값이 작아도 충돌체 반지름이 적용돼야 한다
            SetField(directorComponent, "blockingLayers", (LayerMask)(1 << LayerMask.NameToLayer("Obstacle")));
            directorObject.SetActive(true);
            Physics2D.SyncTransforms();

            // 생성 직후(물리가 겹침을 밀어내기 전)의 위치로 판단한다. 프레임을 넘기면 동적 몸체가 벽에서 밀려나 겹침이 가려진다.
            var spawn = directorComponent.GetType().GetMethod("Spawn", Any);
            for (int i = 0; i < 40; i++)
            {
                var before = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).Select(b => b.gameObject).ToHashSet();
                spawn.Invoke(directorComponent, new object[] { definition });
                Physics2D.SyncTransforms();
                var boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).Select(b => b.gameObject).Single(b => !before.Contains(b));
                // 등장 연출 중에는 충돌체가 꺼져 있을 수 있어 프리팹 충돌체 크기로 직접 계산한다(벽 x=10, 두께 0.5, 보스 반폭 2.0).
                var halfBody = definition.Prefab.GetComponent<BoxCollider2D>().size.x * definition.Prefab.transform.lossyScale.x * 0.5f;
                Assert.That(Mathf.Abs(boss.transform.position.x - 10f), Is.GreaterThanOrEqualTo(halfBody + 0.25f - 0.01f), "보스 충돌체가 벽과 겹쳐 생성됐다: " + boss.transform.position);
                Object.DestroyImmediate(boss);
            }

            yield return null;
        }

        // ---- 플레이어 공격 질의(충돌체 가장자리 기준)가 보스를 찾는다 ----

        [UnityTest]
        public IEnumerator PlayerAttackQuery_FindsBossAtBodyEdge([ValueSource(nameof(BossNames))] string name)
        {
            var go = SpawnStatic(name);
            go.transform.position = new Vector2(500f, 500f);
            Physics2D.SyncTransforms();
            yield return null;
            var collider = go.GetComponent<Collider2D>();
            var halfWidth = collider.bounds.extents.x;
            // 몸 가장자리 바로 바깥(0.5)에서 반경 1짜리 질의: 충돌체 가장자리까지 0.5라 맞는다.
            var results = new List<SkillTarget>();
            SkillTargetQuery.Collect((Vector2)go.transform.position + Vector2.right * (halfWidth + 0.5f), 1f, ~0, null, results);
            Assert.That(results.Any(r => r.Component != null && r.Component.gameObject == go), Is.True, name + ": 플레이어 공격 질의가 보스를 찾아야 한다");
        }
    }
}
#endif
