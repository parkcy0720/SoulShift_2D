#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 3종(Boss_Mid1·Boss_Mid2·Boss_Final) 프리팹의 피격·사망·등장 연결(#237)을 숫자로 확인한다.
    /// 클립 규격(프레임 이름·FPS·반복·Max Size 4096), 피격 우선순위·최소 간격, 사망 연출(본체 유지·판정 끔·방향 고정·정리 시점), 등장(무적·정지·충돌체·FX·복구).
    /// BossEntrance·BossPatternController는 Assembly-CSharp에 있어 리플렉션으로 다룬다. 측정값은 [BossLife] 접두어로 남긴다.
    /// </summary>
    public sealed class BossLifeCyclePlayModeTests
    {
        private const string Folder = "Assets/_Project/Prefabs/Bosses/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Names = { "Boss_Mid1", "Boss_Mid2", "Boss_Final" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        private static string CharacterOf(string name) => name == "Boss_Mid1" ? "warden" : name == "Boss_Mid2" ? "inspector" : "hunter";

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public EnemyBrain2D Brain;
            public Animator Animator;
            public BossHitReaction Hit;
            public BossDeathSequence Death;
            public Component Entrance;
            public Component Controller;
            public Transform Target;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
        }

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var fx in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "BossSpriteFx")) Object.Destroy(fx.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        // ── 도우미 ──────────────────────────────────────────────────────

        private static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            return property != null ? property.GetValue(target) : type.GetField(member, Any).GetValue(target);
        }

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        private Transform DummyTarget(Vector2 position)
        {
            var go = new GameObject("DummyTarget") { transform = { position = position } };
            spawned.Add(go);
            return go.transform;
        }

        private Boss SpawnBoss(string name, Vector2 position, Transform target, bool brainOn, bool controllerOn = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);
            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Brain = instance.GetComponent<EnemyBrain2D>(),
                Animator = instance.GetComponentInChildren<Animator>(),
                Hit = instance.GetComponent<BossHitReaction>(),
                Death = instance.GetComponent<BossDeathSequence>(),
                Entrance = instance.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossEntrance"),
                Controller = instance.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController"),
                Target = target,
            };
            Assert.That(boss.Hit, Is.Not.Null, name + " BossHitReaction");
            Assert.That(boss.Death, Is.Not.Null, name + " BossDeathSequence");
            Assert.That(boss.Entrance, Is.Not.Null, name + " BossEntrance");
            // 이 테스트는 피격·사망·등장만 본다. 일반 공격·패턴은 따로 켠 테스트에서만 허용한다.
            var sequence = instance.GetComponent<BossAttackSequence>();
            if (!brainOn) boss.Brain.enabled = false;
            if (!controllerOn && boss.Controller != null) ((Behaviour)boss.Controller).enabled = false;
            if (!brainOn && sequence != null) sequence.enabled = false;
            return boss;
        }

        private static string ClipName(Boss boss)
        {
            var info = boss.Animator.GetCurrentAnimatorClipInfo(0);
            return info.Length > 0 ? info[0].clip.name : "none";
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

        private static IEnumerator Frames(int count)
        {
            for (var i = 0; i < count; i++) yield return null;
        }

        private static bool AllCollidersOff(GameObject go) => go.GetComponentsInChildren<Collider2D>(true).All(c => !c.enabled);

        private static bool AnyColliderOn(GameObject go) => go.GetComponentsInChildren<Collider2D>(true).Any(c => c.enabled);

        // ── 에셋·프리팹 구성 ─────────────────────────────────────────────

        [Test]
        public void Clips_HitDeathCorpseEntrance_MatchSheetsForEightDirections([ValueSource(nameof(Names))] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var clips = prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController.animationClips.ToDictionary(c => c.name, c => c);
            var c0 = CharacterOf(name);
            var table = new[]
            {
                (BossLifeMotion.HitPrefix, $"{c0}_hit_8dir", BossLifeMotion.HitFrames, BossLifeMotion.HitFps, false),
                (BossLifeMotion.DeathPrefix, $"{c0}_death_8dir", BossLifeMotion.DeathFrames, BossLifeMotion.DeathFps, false),
                (BossLifeMotion.CorpsePrefix, $"{c0}_defeated_8dir", 1, BossLifeMotion.DeathFps, true),
                (BossLifeMotion.EntrancePrefix, $"{c0}_entrance_8dir", BossLifeMotion.EntranceFrames, BossLifeMotion.EntranceFps, false),
            };
            foreach (var (prefix, sheet, frames, fps, loop) in table)
            {
                foreach (var dir in Directions)
                {
                    var clipName = prefix + dir;
                    Assert.That(clips.ContainsKey(clipName), Is.True, name + " " + clipName);
                    var clip = clips[clipName];
                    Assert.That(clip.frameRate, Is.EqualTo(fps), clipName + " fps");
                    Assert.That(clip.isLooping, Is.EqualTo(loop), clipName + " loop");
                    Assert.That(clip.length, Is.EqualTo(frames / fps).Within(0.001f), clipName + " 길이");
                    var keys = AnimationUtility.GetObjectReferenceCurve(clip, AnimationUtility.GetObjectReferenceCurveBindings(clip).Single());
                    Assert.That(keys.Length, Is.EqualTo(frames), clipName);
                    for (var i = 0; i < frames; i++) Assert.That(keys[i].value.name, Is.EqualTo($"{sheet}_{dir}_{i}"), clipName + " 프레임 " + i);
                }
            }
        }

        [Test]
        public void WideSheets_KeepMaxSize4096_AndAreNotDownscaled([ValueSource(nameof(Names))] string name)
        {
            var c0 = CharacterOf(name);
            var paths = new[]
            {
                $"Assets/_Project/Art/Characters/Generated/BossHitDeath_v2/Sheets/{c0}_death_8dir.png",
                $"Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets/{c0}_entrance_8dir.png",
                $"Assets/_Project/Art/Characters/Generated/BossCompletion_v1/Sheets/{c0}_entrance_fx.png",
            };
            foreach (var path in paths)
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.maxTextureSize, Is.EqualTo(4096), path + " Max Size");
                Assert.That(importer.GetDefaultPlatformTextureSettings().maxTextureSize, Is.EqualTo(4096), path + " 기본 플랫폼 Max Size");
                var texture = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().First().texture;
                Assert.That(texture.width, Is.GreaterThanOrEqualTo(3072), path + " 가져온 텍스처 폭(원본 3072 이상, 줄어들면 픽셀이 뭉개진다)");
            }
        }

        [Test]
        public void Prefabs_HaveLifeComponents_AndEntranceFxFrames([ValueSource(nameof(Names))] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            Assert.That(prefab.GetComponent<BossHitReaction>(), Is.Not.Null);
            var death = prefab.GetComponent<BossDeathSequence>();
            Assert.That(death, Is.Not.Null);
            Assert.That(death.TotalSeconds, Is.EqualTo(14f / 12f + 0.5f).Within(0.001f), "사망 클립 길이 + 마지막 자세 유지");
            var entrance = prefab.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossEntrance");
            var fx = (Sprite[])Get(entrance, "fxFrames");
            Assert.That(fx.Select(s => s.name), Is.EqualTo(Enumerable.Range(0, 12).Select(i => $"{CharacterOf(name)}_entrance_fx_ALL_{i}")));
            Assert.That(prefab.GetComponent<EnemyStatusEffects>(), Is.Not.Null);
        }

        // ── 피격 ───────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Hit_PlaysOverlayOnce_ThenReturnsToIdle_WithoutStaggerOrInvulnerability([ValueSource(nameof(Names))] string name)
        {
            var boss = SpawnBoss(name, new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: false);
            yield return Frames(3);
            var hp = boss.Lifecycle.Health.CurrentHealth;
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True);
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("Hit_S"), "처음 방향(S)의 피격 모션");
            Assert.That(boss.Hit.PlayCount, Is.EqualTo(1));

            // 최소 간격 안의 연속 피격은 모션을 다시 시작하지 않지만 피해는 그대로 들어간다(무적·경직 없음).
            yield return new WaitForSeconds(0.1f);
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True);
            yield return null;
            Assert.That(boss.Hit.PlayCount, Is.EqualTo(1), "0.3초 안의 연속 피격은 다시 재생하지 않는다");
            Assert.That(boss.Lifecycle.Health.CurrentHealth, Is.EqualTo(hp - 2f).Within(0.001f), "피격이 피해를 막지 않는다");

            yield return new WaitForSeconds(BossLifeMotion.HitDuration + 0.1f);
            Assert.That(ClipName(boss), Is.EqualTo("Idle_S"), "모션이 끝나면 대기로 복귀");
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True);
            yield return null;
            Debug.Log($"[BossLife] {name} 피격 재생 횟수={boss.Hit.PlayCount}");
            Assert.That(boss.Hit.PlayCount, Is.EqualTo(2), "간격이 지나면 다시 재생");
            Assert.That(ClipName(boss), Is.EqualTo("Hit_S"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Hit_DoesNotReplaceBasicAttackMotion_OrCancelIt()
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss("Boss_Mid1", origin, DummyTarget(origin + new Vector2(1f, 0f)), brainOn: true);
            boss.Object.GetComponent<BossAttackSequence>().enabled = true;
            yield return WaitUntil(() => boss.Object.GetComponent<BossAttackSequence>().IsAttacking, 3f, "공격 시작");
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("Attack_E"));
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True);
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("Attack_E"), "공격 모션 중에는 피격 모션을 재생하지 않는다");
            Assert.That(boss.Hit.PlayCount, Is.EqualTo(0));
            Assert.That(boss.Object.GetComponent<BossAttackSequence>().IsAttacking, Is.True, "피격이 공격을 취소하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Hit_DoesNotReplaceOrCancelFinalBossPattern()
        {
            var boss = SpawnBoss("Boss_Final", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: true, controllerOn: true);
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Shockwave });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            Set(boss.Controller, "shockwaveTelegraphSeconds", 2f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            boss.Object.GetComponent<BossAttackSequence>().enabled = false;
            yield return WaitUntil(() => Get(boss.Controller, "Phase").ToString() == "Telegraph", 3f, "충격파 예고");
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("ShockwaveWindup_E"));
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True);
            yield return new WaitForSeconds(0.2f);
            Assert.That(ClipName(boss), Is.EqualTo("ShockwaveWindup_E"), "패턴 모션 중에는 피격 모션을 재생하지 않는다");
            Assert.That(boss.Hit.PlayCount, Is.EqualTo(0));
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Telegraph"), "피격이 패턴을 취소하지 않는다");
            ((Behaviour)boss.Controller).enabled = false;
        }

        // ── 사망 ───────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_KeepsBodyAndPlaysFixedDirectionOnce_ThenCleansUpAfterPresentation([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(30f, 0f)), brainOn: true);
            yield return WaitUntil(() => ClipName(boss) == "Walk_E", 3f, "동쪽으로 걷기");
            var completed = 0;
            boss.Death.Completed += _ => completed++;

            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            var diedAt = Time.time;
            yield return null;
            Assert.That(boss.Object != null, Is.True, "사망 즉시 본체를 지우면 연출이 가려진다");
            Assert.That(ClipName(boss), Is.EqualTo("Death_E"), "사망 시점의 방향(E)으로 사망 모션 시작");
            Assert.That(boss.Death.IsPlaying, Is.True);
            Assert.That(AllCollidersOff(boss.Object), Is.True, "연출 중 판정은 모두 꺼진다");
            Assert.That(boss.Brain.enabled, Is.False, "AI는 꺼진다");
            Assert.That(boss.Lifecycle.ApplyDamage(5f), Is.False, "죽은 보스는 더 이상 피해를 받지 않는다");

            // 연출 중 목표가 반대편으로 가도 방향은 시작 때 고정이다.
            boss.Target.position = origin + new Vector2(-30f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(ClipName(boss), Is.EqualTo("Death_E"), "중간에도 방향이 바뀌지 않는다");
            Assert.That(boss.Object != null, Is.True);

            yield return new WaitForSeconds(BossLifeMotion.DeathClipDuration - 0.5f + 0.15f);
            Assert.That(boss.Object != null, Is.True, "클립이 끝나도 마지막 자세를 잠시 유지한다");
            Assert.That(ClipName(boss), Is.EqualTo("Corpse_E"), "사망 클립 뒤 같은 방향의 처치 자세");

            yield return WaitUntil(() => boss.Object == null, 3f, "본체 정리");
            Debug.Log($"[BossLife] {name} 사망 연출 {Time.time - diedAt:F2}s (기대 {boss.Death.TotalSeconds:F2}) 완료 알림={completed}");
            Assert.That(Time.time - diedAt, Is.EqualTo(BossLifeMotion.DeathPresentationDuration(14f / 12f, 0.5f)).Within(0.15f));
            Assert.That(completed, Is.EqualTo(1), "완료 알림은 한 번");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_StopsFinalBossPatternsAttacksAndClearsEffects()
        {
            var boss = SpawnBoss("Boss_Final", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: true, controllerOn: true);
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Shockwave });
            Set(boss.Controller, "cooldownSeconds", 0.1f);
            Set(boss.Controller, "shockwaveTelegraphSeconds", 0.2f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Started.Add(k)));
            yield return WaitUntil(() => (int)Get(boss.Controller, "FxCount") > 0, 4f, "충격파 FX");
            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            var started = boss.Started.Count;
            yield return null;
            Assert.That((int)Get(boss.Controller, "FxCount"), Is.EqualTo(0), "사망하면 패턴 FX가 정리된다");
            yield return new WaitForSeconds(0.8f);
            Assert.That(boss.Started.Count, Is.EqualTo(started), "사망 연출 중에는 새 패턴이 시작하지 않는다");
            Assert.That(boss.Object.GetComponent<BossAttackSequence>().IsAttacking, Is.False, "공격도 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_Pause_FreezesPresentation_AndResumes()
        {
            var boss = SpawnBoss("Boss_Mid1", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: false);
            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            yield return new WaitForSeconds(0.3f);
            Time.timeScale = 0f;
            var elapsed = boss.Death.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(2.2f); // 전체 연출(1.67초)보다 긴 실시간
            Assert.That(boss.Object != null, Is.True, "일시정지 중에는 정리되지 않는다");
            Assert.That(boss.Death.ElapsedSeconds, Is.EqualTo(elapsed).Within(0.0001f), "일시정지 중 연출 시간이 흐르지 않는다");
            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Object == null, 3f, "재개 후 정리");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Death_DestroyNow_SkipsPresentationWithoutCompletedEvent()
        {
            var boss = SpawnBoss("Boss_Mid2", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: false);
            var completed = 0;
            boss.Death.Completed += _ => completed++;
            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            yield return new WaitForSeconds(0.2f);
            boss.Death.DestroyNow();
            yield return null;
            Assert.That(boss.Object == null, Is.True, "즉시 정리");
            Assert.That(completed, Is.EqualTo(0));
        }

        // ── 등장 ───────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Entrance_Invulnerable_Frozen_NoColliders_ThenRestored([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(0f, 30f)), brainOn: true);
            yield return Frames(3);
            var hp = boss.Lifecycle.Health.CurrentHealth;
            var collidersBefore = boss.Object.GetComponentsInChildren<Collider2D>(true).Count(c => c.enabled);
            Assert.That(collidersBefore, Is.GreaterThan(0));

            Assert.That((bool)boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { new Vector2(0f, 1f) }), Is.True);
            Assert.That((bool)boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { new Vector2(0f, 1f) }), Is.False, "등장은 한 번만");
            var started = Time.time;
            yield return null;
            Assert.That(ClipName(boss), Is.EqualTo("Entrance_N"), "목표가 위쪽이면 Entrance_N");
            Assert.That((bool)Get(boss.Entrance, "IsPlaying"), Is.True);
            Assert.That(boss.Lifecycle.Health.IsInvulnerable, Is.True);
            Assert.That(boss.Lifecycle.ApplyDamage(50f), Is.False, "등장 중에는 피해를 무시한다");
            Assert.That(boss.Lifecycle.Health.CurrentHealth, Is.EqualTo(hp));
            Assert.That(AllCollidersOff(boss.Object), Is.True, "등장 중 콜라이더 비활성");
            Assert.That(boss.Brain.enabled, Is.False, "AI 정지");
            var fx = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "BossSpriteFx").ToArray();
            Assert.That(fx.Length, Is.EqualTo(1), "등장 FX는 한 번만");
            Assert.That(fx[0].GetComponent<SpriteRenderer>().sprite.name, Does.StartWith($"{CharacterOf(name)}_entrance_fx_ALL_"));
            var visual = boss.Animator.transform;
            Assert.That(Vector2.Distance(fx[0].position, visual.position), Is.LessThan(0.05f), "발(Visual 기준점) 위치");
            Assert.That(fx[0].lossyScale.x, Is.EqualTo(visual.lossyScale.x).Within(0.001f), "몸체와 같은 월드 배율");
            Assert.That(fx[0].GetComponent<SpriteRenderer>().sortingOrder, Is.LessThan(boss.Animator.GetComponent<SpriteRenderer>().sortingOrder), "바닥 효과라 몸 아래");

            yield return WaitUntil(() => !(bool)Get(boss.Entrance, "IsPlaying"), 3f, "등장 끝");
            Debug.Log($"[BossLife] {name} 등장 {Time.time - started:F2}s (기대 {BossLifeMotion.EntranceDuration:F2})");
            Assert.That(Time.time - started, Is.EqualTo(BossLifeMotion.EntranceDuration).Within(0.15f));
            yield return null;
            Assert.That(boss.Lifecycle.Health.IsInvulnerable, Is.False);
            Assert.That(boss.Object.GetComponentsInChildren<Collider2D>(true).Count(c => c.enabled), Is.EqualTo(collidersBefore), "켜져 있던 충돌체만 복구");
            Assert.That(boss.Brain.enabled, Is.True, "AI 복구");
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "BossSpriteFx"), Is.EqualTo(0), "FX 정리");
            Assert.That(ClipName(boss), Does.StartWith("Idle_").Or.StartWith("Walk_"), "대기·이동으로 복귀");
            Assert.That(boss.Lifecycle.ApplyDamage(1f), Is.True, "끝나면 피해를 받는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Entrance_Pause_FreezesTimer_AndBlocksFinalBossPatterns()
        {
            var boss = SpawnBoss("Boss_Final", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: true, controllerOn: true);
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Radial });
            Set(boss.Controller, "cooldownSeconds", 0.1f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Started.Add(k)));
            boss.Object.GetComponent<BossAttackSequence>().enabled = false;
            yield return Frames(2);
            boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { Vector2.right });
            yield return new WaitForSeconds(0.45f);
            Assert.That(boss.Started, Is.Empty, "등장 중에는 패턴이 시작하지 않는다(쿨다운 0.1초가 지났어도)");

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That((bool)Get(boss.Entrance, "IsPlaying"), Is.True, "일시정지 중에는 등장 시간이 흐르지 않는다");
            Time.timeScale = 1f;
            yield return WaitUntil(() => !(bool)Get(boss.Entrance, "IsPlaying"), 3f, "재개 후 등장 끝");
            yield return WaitUntil(() => boss.Started.Count > 0, 3f, "등장이 끝나면 패턴이 시작한다");
            ((Behaviour)boss.Controller).enabled = false;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Entrance_DisabledMidway_RestoresEverythingAndNeverReplays()
        {
            var boss = SpawnBoss("Boss_Mid2", new Vector2(500f, 500f), DummyTarget(new Vector2(560f, 500f)), brainOn: true);
            yield return Frames(2);
            boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { Vector2.right });
            yield return new WaitForSeconds(0.2f);
            Assert.That((bool)Get(boss.Entrance, "IsPlaying"), Is.True);

            ((Behaviour)boss.Entrance).enabled = false; // 풀 반환·비활성
            Assert.That(boss.Lifecycle.Health.IsInvulnerable, Is.False, "무적이 남지 않는다");
            Assert.That(AnyColliderOn(boss.Object), Is.True, "충돌체 복구");
            Assert.That(boss.Brain.enabled, Is.True, "AI 복구");
            yield return null;
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "BossSpriteFx"), Is.EqualTo(0), "FX 정리");

            ((Behaviour)boss.Entrance).enabled = true;
            Assert.That((bool)boss.Entrance.GetType().GetMethod("Begin").Invoke(boss.Entrance, new object[] { Vector2.right }), Is.False, "다시 켜도 등장은 반복하지 않는다");
        }
    }
}
#endif
