#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
namespace SoulShift.Bosses.Tests
{
    public sealed class BossInspectorArtV2PlayModeTests : ExecutionerPatternTestBase
    {
        private Boss SpawnInspector(BossPatternKind kind, string name)
        {
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab");
            var definition=UnityEditor.AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_Mid2.asset");
            var instance=Object.Instantiate(prefab);spawned.Add(instance);
            var life=instance.GetComponent<EnemyLifecycle2D>();Assert.That(life.Configure(definition.Enemy,player.transform),Is.True);
            life.Brain.enabled=false;
            foreach(var b in instance.GetComponents<MonoBehaviour>())if(b.GetType().Name is "BossMeleeDamageAdapter" or "EnemyMeleeDamageAdapter" or "BossAttackSequence")b.enabled=false;
            var boss=new Boss{Object=instance,Lifecycle=life,Controller=Find(instance,"BossPatternController"),Module=Find(instance,name)};
            Set(boss.Controller,"patternOrder",new[]{kind});Set(boss.Controller,"cooldownSeconds",.1f);Rebind(boss);return boss;
        }

        [UnityTest]
        public IEnumerator TrackingLockFlashes_AndFiringBodyKeepsExactHitWidth()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));var boss=SpawnInspector(BossPatternKind.TrackingBeam,"BossTrackingBeamPattern");
            yield return WaitUntil(()=>Get(boss.Module,"Step").ToString()=="Lock",6f,"조준 고정");
            Assert.That((GameObject)Get(boss.Module,"lockVfx"),Is.Not.Null);
            yield return WaitUntil(()=>Get(boss.Module,"Step").ToString()=="Fire",4f,"광선 발사");
            var beam=(Component)Object.FindFirstObjectByType(FindType("SoulShift.Player.BossBeamVfx"));
            var body=(SpriteRenderer)Get(beam,"Body");
            Assert.That(body.size.y*body.transform.lossyScale.y,Is.EqualTo((float)Get(boss.Module,"beamWidth")).Within(.001f));
        }

        [UnityTest]
        public IEnumerator WatcherFiresVisibleBolts_WithoutInstantBeam_AndCancelClearsThem()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));var boss=SpawnInspector(BossPatternKind.WatcherEyes,"BossWatcherEyesPattern");
            yield return WaitUntil(()=>(int)Get(boss.Module,"ShotsFired")>0,6f,"감시안 발사");
            Assert.That(Object.FindObjectsByType(FindType("SoulShift.Player.BossBeamVfx"),FindObjectsSortMode.None).Length,Is.Zero,"실제 탄보다 먼저 닿는 광선 없음");
            var shot=Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None).First();
            var body=shot.transform.Find("BossLoopFx").GetComponent<SpriteRenderer>();
            Assert.That(body.sprite.name,Does.StartWith("WatcherBolt_v2"));
            Assert.That(body.bounds.size.x,Is.LessThanOrEqualTo((float)Get(boss.Module,"shotHitRadius")*2f+.001f));
            Assert.That(body.GetComponent(FindType("SoulShift.Player.BossProjectileTrailFx")),Is.Not.Null);
            AssertProjectileDecoration(body);
            StopTicking(boss);yield return null;
            Assert.That(Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None).Length,Is.Zero);
        }

        [UnityTest]
        public IEnumerator TeleportImpactOccursAtStrike_AndUsesActualRadius()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));var boss=SpawnInspector(BossPatternKind.Teleport,"BossTeleportPattern");
            yield return WaitUntil(()=>(int)Get(boss.Module,"Strikes")>0,6f,"순간이동 타격");
            var fx=Object.FindObjectsByType(FindType("SoulShift.Integration.BossSpriteFx"),FindObjectsSortMode.None).Cast<Component>()
                .First(c=>((Sprite[])Get(c,"Frames"))[0].name.StartsWith("TeleportStrike_v2"));
            Assert.That(fx.transform.localScale.x*4f,Is.EqualTo((float)Get(boss.Module,"strikeRadius")*2f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator PrismDefaultShowsFourArms_AndFiringWidthIsUnchanged()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));var boss=SpawnInspector(BossPatternKind.PrismCross,"BossPrismCrossPattern");
            yield return WaitUntil(()=>Get(boss.Module,"Step").ToString()=="Telegraph",5f,"십자 예고");
            Assert.That((int)Get(boss.Module,"VisualCount"),Is.EqualTo(2),"양방향 선 두 줄 = 네 갈래");
            yield return WaitUntil(()=>Get(boss.Module,"Step").ToString()=="Fire",4f,"십자 발사");
            var lines=Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(l=>l.name=="PrismCrossLine").ToArray();
            Assert.That(lines.Length,Is.EqualTo(2));
            foreach(var line in lines)Assert.That(line.startWidth,Is.EqualTo(.6f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator HomingBodyFitsHitDiameter_AndTrailFreezesOnPause()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));var boss=SpawnInspector(BossPatternKind.HomingBarrage,"BossHomingBarragePattern");
            var type=FindType("SoulShift.Integration.BossHomingProjectile");
            yield return WaitUntil(()=>Object.FindObjectsByType(type,FindObjectsSortMode.None).Length>0,5f,"유도탄 발사");
            var shot=(Component)Object.FindObjectsByType(type,FindObjectsSortMode.None)[0];
            var body=shot.transform.Find("BossLoopFx").GetComponent<SpriteRenderer>();
            Assert.That(body.bounds.size.x,Is.LessThanOrEqualTo((float)Get(boss.Module,"shotHitRadius")*2f+.001f));
            AssertProjectileDecoration(body);
            yield return null;Time.timeScale=0;var ghost=body.transform.Find("ProjectileTrail_0");var position=ghost.position;
            yield return new WaitForSecondsRealtime(.1f);Assert.That(ghost.position,Is.EqualTo(position));Time.timeScale=1;
        }

        [Test]
        public void TenDedicatedInspectorClipsExist()
        {
            foreach(var id in new[]{"tracking_beam","watcher_eyes","teleport","homing_barrage","prism_cross"})
                foreach(var prefix in new[]{"boss.","boss.warning."})Assert.That(Resources.Load<AudioClip>("SoulSfx/"+prefix+id),Is.Not.Null,prefix+id);
        }

        private static void AssertProjectileDecoration(SpriteRenderer body)
        {
            var halo=body.transform.Find("ProjectileHalo").GetComponent<LineRenderer>();
            Assert.That(halo.loop,Is.True);
            Assert.That(halo.positionCount,Is.EqualTo(16));
            Assert.That(halo.GetPosition(0).magnitude,Is.GreaterThan(.9f),"중심 탄 바깥의 빈 장식 고리");
            Assert.That(body.GetComponentsInChildren<Collider2D>(),Is.Empty,"장식에 피해 판정 없음");
            Assert.That(body.transform.Find("ProjectileTrail_2"),Is.Not.Null,"세 번째 잔상");
            Assert.That(body.transform.Find("ProjectileTrail_0").GetComponent<SpriteRenderer>().color.a,Is.GreaterThanOrEqualTo(.6f));
        }
    }
}
#endif
