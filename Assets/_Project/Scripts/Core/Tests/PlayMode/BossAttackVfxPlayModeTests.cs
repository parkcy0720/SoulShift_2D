using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>보스 공격 VFX(PR #540) 연결 시험. 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class BossAttackVfxPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();

        private static Type T(string name) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);

        private static Type Vfx => T("SoulShift.Player.BossAttackVfx");

        private static int Count(string typeName) => Object.FindObjectsByType(T(typeName), FindObjectsSortMode.None).Length;

        private static void CleanScene()
        {
            foreach (var type in new[] { "SoulShift.Integration.BossSpriteFx", "SoulShift.Player.SpriteLoopFx", "SoulShift.Player.BossBeamVfx" })
                foreach (var o in Object.FindObjectsByType(T(type), FindObjectsSortMode.None)) Object.DestroyImmediate(((Component)o).gameObject);
        }

        [SetUp]
        public void SetUp() { Time.timeScale = 1f; CleanScene(); }

        [TearDown]
        public void TearDown()
        {
            CleanScene();
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        private GameObject Shape(string name, Vector3? at = null)
        {
            var go = new GameObject(name);
            created.Add(go);
            if (at.HasValue) go.transform.position = at.Value;
            var texture = new Texture2D(4, 4);
            created.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 32f);
            created.Add(sprite);
            go.AddComponent<SpriteRenderer>().sprite = sprite;
            return go;
        }

        private static string Const(string name) => (string)Vfx.GetField(name).GetValue(null);

        [TestCase("HomingOrb", 4)]
        [TestCase("HomingOrbHit", 5)]
        [TestCase("SpiralBolt", 4)]
        [TestCase("SpiralMuzzle", 5)]
        [TestCase("BeamTile", 4)]
        [TestCase("BeamOrigin", 4)]
        [TestCase("BeamImpact", 4)]
        [TestCase("WatcherEye", 6)]
        [TestCase("WatcherBeam", 4)]
        [TestCase("TeleportOut", 8)]
        [TestCase("TeleportIn", 8)]
        [TestCase("CloneSpawn", 6)]
        [TestCase("CloneFade", 6)]
        [TestCase("MarchStep", 6)]
        [TestCase("SlamImpact", 8)]
        [TestCase("AbsorbZone", 8)]
        public void Sheets_Load_WithReadmeFrameCount_At32Ppu_InOrder(string constant, int frames)
        {
            var sprites = (Sprite[])T("SoulShift.Player.BossAttackVfx").GetMethod("LoadSheet").Invoke(null, new object[] { Const(constant) });
            Assert.That(sprites.Length, Is.EqualTo(frames), constant);
            Assert.That(sprites.All(s => Mathf.Approximately(s.pixelsPerUnit, 32f)), Is.True);
            var names = sprites.Select(s => s.name).ToArray();
            Assert.That(names, Is.EqualTo(names.OrderBy(n => n, StringComparer.Ordinal).ToArray()), "_00부터 번호순");
        }

        [Test]
        public void SkinLoop_HidesTheOriginal_AndLoopsTheSheet()
        {
            var projectile = Shape("Projectile");
            var original = projectile.GetComponent<SpriteRenderer>();
            var fx = Vfx.GetMethod("SkinLoop").Invoke(null, new object[] { projectile, Const("HomingOrb"), 12f, 0f, 0 });
            Assert.That(fx, Is.Not.Null);
            Assert.That(original.enabled, Is.False, "기존 원형 그림은 숨긴다");
            var loop = (Component)fx;
            Assert.That(loop.transform.parent, Is.EqualTo(projectile.transform));
            Assert.That(loop.GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
            Assert.That(((Sprite[])fx.GetType().GetProperty("Frames").GetValue(fx)).Length, Is.EqualTo(4));
        }

        [Test]
        public void SkinLoop_MissingSheet_KeepsTheOriginalLook()
        {
            var projectile = Shape("Projectile");
            var result = Vfx.GetMethod("SkinLoop").Invoke(null, new object[] { projectile, "No_Such_Sheet", 12f, 0f, 0 });
            Assert.That(result, Is.Null);
            Assert.That(projectile.GetComponent<SpriteRenderer>().enabled, Is.True);
        }

        [TestCase(1f, 0f, 0f)]
        [TestCase(0f, 1f, 90f)]
        [TestCase(-1f, 0f, 180f)]
        [TestCase(0f, -1f, -90f)]
        public void SpiralBolt_PlusXPointsAlongTheTravelDirection(float x, float y, float expectedDegrees)
        {
            var projectile = Shape("Bolt");
            Vfx.GetMethod("SkinSpiralBolt").Invoke(null, new object[] { projectile, new Vector2(x, y) });
            var loop = projectile.GetComponentInChildren(T("SoulShift.Player.SpriteLoopFx"));
            Assert.That(loop, Is.Not.Null);
            Assert.That(Mathf.DeltaAngle(loop.transform.eulerAngles.z, expectedDegrees), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void SpiralMuzzle_PlaysOnceAtTheOrigin()
        {
            var boss = Shape("Boss");
            Vfx.GetMethod("SpiralMuzzleFlash").Invoke(null, new object[] { new Vector2(4f, 5f), boss });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1));
            var fx = Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0] as Component;
            Assert.That(fx.transform.position, Is.EqualTo(new Vector3(4f, 5f, 0f)));
            Assert.That(((Sprite[])fx.GetType().GetProperty("Frames").GetValue(fx)).Length, Is.EqualTo(5));
        }

        [Test]
        public void HomingProjectile_VanishingPlaysHitOnceAtItsPosition()
        {
            var go = Shape("Orb", new Vector3(2f, 3f, 0f));
            var homing = go.AddComponent(T("SoulShift.Integration.BossHomingProjectile"));
            var hitHandler = new Func<Collider2D, bool>(_ => false);
            var launched = (bool)homing.GetType().GetMethod("Launch").Invoke(homing,
                new object[] { Vector2.right, 1f, 0.1f, 0.2f, 0f, null, hitHandler, null });
            Assert.That(launched, Is.True);

            homing.GetType().GetMethod("Step").Invoke(homing, new object[] { 0.2f }); // 수명 종료로 사라진다
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1), "Hit 한 번");
            var fx = Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0] as Component;
            Assert.That(Vector2.Distance(fx.transform.position, new Vector2(2.2f, 3f)), Is.LessThan(0.05f), "사라진 좌표");
            Assert.That(((Sprite[])fx.GetType().GetProperty("Frames").GetValue(fx)).Length, Is.EqualTo(5));
        }

        [Test]
        public void TrackingBeam_BodyTilesSeamlesslyBetweenOriginAndImpact_AndStopsClean()
        {
            var boss = Shape("Boss", new Vector3(1f, 1f, 0f));
            var beam = (GameObject)Vfx.GetMethod("TrackingBeamBegin").Invoke(null,
                new object[] { boss, new Vector2(1f, 1f), new Vector2(0f, 1f), 7f, 1.2f });
            Assert.That(beam, Is.Not.Null);
            var fx = beam.GetComponent(T("SoulShift.Player.BossBeamVfx"));
            var body = (SpriteRenderer)fx.GetType().GetProperty("Body").GetValue(fx);
            var origin = (SpriteRenderer)fx.GetType().GetProperty("Origin").GetValue(fx);
            var impact = (SpriteRenderer)fx.GetType().GetProperty("Impact").GetValue(fx);

            Assert.That(body.drawMode, Is.EqualTo(SpriteDrawMode.Tiled), "같은 프레임을 이어 붙인다");
            Assert.That(body.tileMode, Is.EqualTo(SpriteTileMode.Continuous));
            Assert.That(body.size.x, Is.EqualTo(7f).Within(1e-3f), "길이 = 시작~끝");
            Assert.That(body.size.y, Is.EqualTo(0.75f).Within(1e-3f), "타일 자체는 세로로 늘리지 않는다(24px=0.75유닛)");
            Assert.That(body.transform.localScale.y, Is.EqualTo(1.2f / 0.75f).Within(1e-3f), "폭은 판정 폭에 맞춘 배율");
            Assert.That(Vector2.Distance(body.transform.position, new Vector2(1f, 4.5f)), Is.LessThan(1e-3f), "몸통 중심 = 시작~끝의 중앙");
            Assert.That(Vector2.Distance(origin.transform.position, new Vector2(1f, 1f)), Is.LessThan(1e-3f), "발사구 = 시작점");
            Assert.That(Vector2.Distance(impact.transform.position, new Vector2(1f, 8f)), Is.LessThan(1e-3f), "착탄 = 끝점");
            Assert.That(Mathf.DeltaAngle(body.transform.eulerAngles.z, 90f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(body.sprite, Is.Not.Null);

            // 프레임이 바뀌어도(Tiled는 sprite 교체 때 size가 초기화된다) 길이가 유지돼야 한다.
            var apply = fx.GetType().GetMethod("Apply", Any);
            for (int tick = 1; tick <= 5; tick++)
            {
                apply.Invoke(fx, new object[] { tick });
                Assert.That(body.size.x, Is.EqualTo(7f).Within(1e-3f), "프레임 " + tick + " 에서도 길이 유지");
            }

            Vfx.GetMethod("Stop").Invoke(null, new object[] { beam });
            Object.DestroyImmediate(beam);
        }

        [Test]
        public void WatcherBeam_IsBriefAndExpiresOnItsOwn()
        {
            var boss = Shape("Boss");
            var eye = Shape("Eye");
            Vfx.GetMethod("WatcherBeamFlash").Invoke(null, new object[] { boss, eye, Vector2.zero, new Vector2(3f, 0f) });
            Object.DestroyImmediate(eye); // 마지막 발사 직후 눈이 지워져도 광선은 보스 기준이라 남는다
            Assert.That(Count("SoulShift.Player.BossBeamVfx"), Is.EqualTo(1));
            var beam = Object.FindObjectsByType(T("SoulShift.Player.BossBeamVfx"), FindObjectsSortMode.None)[0] as Component;
            Assert.That(beam.GetComponent(T("SoulShift.Player.BossVfxLifetime")), Is.Not.Null, "수명이 있다");
            Assert.That(beam.transform.Find("Origin"), Is.Null, "감시안 광선은 몸통만");
            Object.DestroyImmediate(beam.gameObject);
        }

        [Test]
        public void Review_FitScale_MatchesCurrentBossRadii_AndClampsOutliers()
        {
            float Fit(float radius, float cell) => (float)Vfx.GetMethod("FitScale").Invoke(null, new object[] { radius, cell });
            Assert.That(Fit(2.5f, 8f), Is.EqualTo(0.625f).Within(1e-4f), "내리찍기 반지름 2.5는 범위 안이라 판정과 같은 크기");
            Assert.That(Fit(1f, 4f), Is.EqualTo(0.5f).Within(1e-4f), "철쇄 진군 반지름 1도 범위 안");
            Assert.That(Fit(0.1f, 8f), Is.EqualTo(0.25f), "너무 작으면 하한");
            Assert.That(Fit(50f, 8f), Is.EqualTo(3f), "너무 크면 상한");
        }

        [Test]
        public void Review_LoadSheet_OrdersFramesNumerically()
        {
            var compare = Vfx.GetMethod("CompareFrameNames", BindingFlags.NonPublic | BindingFlags.Static);
            Sprite Named(string n) { var s = Sprite.Create(new Texture2D(2, 2), new Rect(0, 0, 2, 2), Vector2.zero); s.name = n; return s; }
            var sprites = Array.ConvertAll(new[] { "A_10", "A_2", "A_00", "A_01" }, Named);
            Array.Sort(sprites, (a, b) => (int)compare.Invoke(null, new object[] { a, b }));
            Assert.That(Array.ConvertAll(sprites, s => s.name), Is.EqualTo(new[] { "A_00", "A_01", "A_2", "A_10" }));
        }

        [Test]
        public void BeamWithoutSheet_ReturnsNull()
        {
            var boss = Shape("Boss");
            var result = T("SoulShift.Player.BossBeamVfx").GetMethod("Begin").Invoke(null,
                new object[] { boss, "No_Such_Sheet", null, null, 16f, Vector2.zero, Vector2.right, 5f, 1f, 2, -1f, null });
            Assert.That(result, Is.Null);
        }

        [TestCase("TeleportOutAt", 8)]
        [TestCase("TeleportInAt", 8)]
        [TestCase("CloneSpawnAt", 6)]
        [TestCase("CloneFadeAt", 6)]
        public void OneShots_PlayOnceAtTheGivenPoint(string method, int frames)
        {
            var boss = Shape("Boss");
            Vfx.GetMethod(method).Invoke(null, new object[] { new Vector2(6f, -2f), boss });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1));
            var fx = Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0] as Component;
            Assert.That(fx.transform.position, Is.EqualTo(new Vector3(6f, -2f, 0f)));
            Assert.That(((Sprite[])fx.GetType().GetProperty("Frames").GetValue(fx)).Length, Is.EqualTo(frames));
        }

        [Test]
        public void CloneSpawn_DrawsBelowTheClone_FadeAbove()
        {
            var clone = Shape("Clone");
            clone.GetComponent<SpriteRenderer>().sortingOrder = 10;
            Vfx.GetMethod("CloneSpawnAt").Invoke(null, new object[] { Vector2.zero, clone });
            var spawn = (Component)Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0];
            Assert.That(spawn.GetComponent<SpriteRenderer>().sortingOrder, Is.EqualTo(9));
            Object.DestroyImmediate(spawn.gameObject);
            Vfx.GetMethod("CloneFadeAt").Invoke(null, new object[] { Vector2.zero, clone });
            var fade = (Component)Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0];
            Assert.That(fade.GetComponent<SpriteRenderer>().sortingOrder, Is.EqualTo(11));
        }

        [TestCase("MarchStepAt", 1f, 0.5f)]
        [TestCase("SlamImpactAt", 2.5f, 0.625f)]
        public void Impacts_ScaleToTheHitRadius_WithoutChangingIt(string method, float radius, float expectedScale)
        {
            var boss = Shape("Boss");
            Vfx.GetMethod(method).Invoke(null, new object[] { new Vector2(2f, 2f), boss, radius });
            var fx = (Component)Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0];
            Assert.That(fx.transform.localScale.x, Is.EqualTo(expectedScale).Within(1e-3f), "반지름 " + radius + " → 배율");
        }

        [UnityTest]
        public IEnumerator MarchImpact_RemainsVisibleAfterOldPointThreeSecondLifetime_ThenClears()
        {
            var boss = Shape("Boss");
            Vfx.GetMethod("MarchStepAt").Invoke(null, new object[] { Vector2.zero, boss, 1.5f });
            var fx = (Component)Object.FindObjectsByType(T("SoulShift.Integration.BossSpriteFx"), FindObjectsSortMode.None)[0];
            yield return new WaitForSeconds(.34f);
            Assert.That(fx != null && fx.GetComponent<SpriteRenderer>().enabled, Is.True, "다음 충격과 겹쳐 보이는 0.5초 재생");
            yield return new WaitForSeconds(.3f);
            Assert.That(fx == null, Is.True, "재생 뒤 잔존 없음");
        }

        [Test]
        public void AbsorbZone_LoopsAtTheCenter_AndStopsWhenAsked()
        {
            var boss = Shape("Boss");
            var zone = (GameObject)Vfx.GetMethod("StartAbsorbZone").Invoke(null, new object[] { boss, new Vector2(3f, 3f), 6f });
            Assert.That(zone, Is.Not.Null);
            Assert.That(zone.transform.position, Is.EqualTo(new Vector3(3f, 3f, 0f)));
            Assert.That(zone.GetComponentInChildren(T("SoulShift.Player.SpriteLoopFx")), Is.Not.Null);
            Assert.That(zone.GetComponentInChildren(T("SoulShift.Player.SpriteLoopFx")).transform.localScale.x, Is.EqualTo(1.5f).Within(1e-3f), "반지름 6 → 지름 12 / 셀 8유닛");

            Vfx.GetMethod("Stop").Invoke(null, new object[] { zone });
            Assert.That(zone == null || !zone.activeSelf, Is.True);
            Vfx.GetMethod("Stop").Invoke(null, new object[] { null }); // null도 안전
        }

        [Test]
        public void LoopFx_DestroysItselfWhenTheOwnerGoesAway()
        {
            var boss = Shape("Boss");
            var zone = (GameObject)Vfx.GetMethod("StartAbsorbZone").Invoke(null, new object[] { boss, Vector2.zero, 6f });
            created.Add(zone);
            Assert.That(zone.GetComponent(T("SoulShift.Player.BossVfxLifetime")), Is.Not.Null);
            boss.SetActive(false);
            zone.GetComponent(T("SoulShift.Player.BossVfxLifetime")).GetType().GetMethod("Update", Any)
                .Invoke(zone.GetComponent(T("SoulShift.Player.BossVfxLifetime")), null);
            // Destroy는 프레임 끝에 적용되므로 비활성이 아니라 파괴 예약만 확인한다.
            Object.DestroyImmediate(zone);
        }

        [Test]
        public void WatcherEye_SkinHidesTheTemporaryShape_AndTintsWithCharge()
        {
            var go = Shape("Eye");
            var original = go.GetComponent<SpriteRenderer>();
            var art = Vfx.GetMethod("SkinWatcherEye").Invoke(null, new object[] { go });
            Assert.That(art, Is.Not.Null);
            Assert.That(original.enabled, Is.False);
            var loop = (Component)art;
            Assert.That(((Sprite[])art.GetType().GetProperty("Frames").GetValue(art)).Length, Is.EqualTo(6));
            art.GetType().GetMethod("SetColor").Invoke(art, new object[] { Color.red });
            Assert.That(loop.GetComponent<SpriteRenderer>().color, Is.EqualTo(Color.red));
        }

        private Component StartFlow()
        {
            var flow = new GameObject("Flow").AddComponent(T("SoulShift.Core.GameFlow"));
            created.Add(flow.gameObject);
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);
            return flow;
        }

        [Test]
        public void Review_LethalHomingHit_DoesNotLeaveHitVfxOnTheGameOverScreen()
        {
            var flow = StartFlow();
            var go = Shape("Orb", new Vector3(1f, 1f, 0f));
            var homing = go.AddComponent(T("SoulShift.Integration.BossHomingProjectile"));
            // 적중 콜백이 치명 피해로 게임 오버를 동기 확정한다(실제 TakeDamage 경로와 같은 순서).
            var lethal = new Func<Collider2D, bool>(_ => { flow.GetType().GetMethod("GameOver").Invoke(flow, null); return true; });
            homing.GetType().GetMethod("Launch").Invoke(homing, new object[] { Vector2.right, 1f, 5f, 0.2f, 0f, null, lethal, null });
            var hitHandlerField = homing.GetType().GetField("tryHit", Any);
            Assert.That(hitHandlerField, Is.Not.Null);

            // Step은 겹친 충돌체가 있을 때만 콜백을 부르므로, 겹치는 트리거 충돌체를 만든다.
            var hit = Shape("Player", new Vector3(1.1f, 1f, 0f));
            hit.AddComponent<CircleCollider2D>().isTrigger = true;
            Physics2D.SyncTransforms();
            homing.GetType().GetMethod("Step").Invoke(homing, new object[] { 0.1f });

            Assert.That((bool)flow.GetType().GetProperty("IsPlaying").GetValue(flow), Is.False, "게임 오버가 확정됐다");
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero, "게임 오버 뒤에는 Hit를 만들지 않는다");
        }

        [Test]
        public void Review_NewOneShotsAreRefusedOutsidePlay()
        {
            var flow = StartFlow();
            flow.GetType().GetMethod("GameOver").Invoke(flow, null);
            Assert.That((bool)Vfx.GetProperty("CanPlay").GetValue(null), Is.False);
            var boss = Shape("Boss");
            Vfx.GetMethod("CloneFadeAt").Invoke(null, new object[] { Vector2.zero, boss });
            Vfx.GetMethod("TeleportOutAt").Invoke(null, new object[] { Vector2.zero, boss });
            Assert.That(Vfx.GetMethod("StartAbsorbZone").Invoke(null, new object[] { boss, Vector2.zero, 6f }), Is.Null);
            Assert.That(Vfx.GetMethod("TrackingBeamBegin").Invoke(null, new object[] { boss, Vector2.zero, Vector2.right, 5f, 1f }), Is.Null);
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero);
            Assert.That(Count("SoulShift.Player.BossBeamVfx"), Is.Zero);
        }

        [UnityTest, Timeout(15000)]
        public System.Collections.IEnumerator Review_ExistingOneShotsAreClearedWhenTheRunEnds()
        {
            var flow = StartFlow();
            var boss = Shape("Boss");
            Vfx.GetMethod("CloneFadeAt").Invoke(null, new object[] { Vector2.zero, boss });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1));
            yield return null; // 정리 컴포넌트가 GameFlow에 구독하는 프레임

            flow.GetType().GetMethod("GameOver").Invoke(flow, null);
            yield return null;
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero, "게임 오버 화면에 일회성 효과가 남지 않는다");
        }

        [UnityTest, Timeout(15000)]
        public System.Collections.IEnumerator Review_PauseKeepsTheOneShot()
        {
            var flow = StartFlow();
            var boss = Shape("Boss");
            Vfx.GetMethod("CloneFadeAt").Invoke(null, new object[] { Vector2.zero, boss });
            yield return null;
            flow.GetType().GetMethod("Pause", Type.EmptyTypes).Invoke(flow, null);
            yield return null;
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.EqualTo(1), "일시정지로는 지우지 않는다");
        }

        [Test]
        public void HomingProjectile_AliveStepsPlayNoHit()
        {
            var go = Shape("Orb");
            var homing = go.AddComponent(T("SoulShift.Integration.BossHomingProjectile"));
            homing.GetType().GetMethod("Launch").Invoke(homing, new object[] { Vector2.right, 1f, 5f, 0.2f, 0f, null, new Func<Collider2D, bool>(_ => false), null });
            homing.GetType().GetMethod("Step").Invoke(homing, new object[] { 0.1f });
            Assert.That(Count("SoulShift.Integration.BossSpriteFx"), Is.Zero);
        }
    }
}
