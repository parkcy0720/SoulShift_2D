#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossHunterArtV2PlayModeTests : ExecutionerPatternTestBase
    {
        private Boss SpawnHunter(BossPatternKind kind)
        {
            foreach(var b in player.GetComponentsInChildren<MonoBehaviour>())if(b.GetType().Name.Contains("AutoAttack")||b.GetType().Name=="PlayerMovement")b.enabled=false;
            var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Final.prefab");
            var definition=UnityEditor.AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_Final.asset");
            var instance=Object.Instantiate(prefab);spawned.Add(instance);
            var life=instance.GetComponent<EnemyLifecycle2D>();Assert.That(life.Configure(definition.Enemy,player.transform),Is.True);
            life.Brain.enabled=false;
            foreach(var b in instance.GetComponents<MonoBehaviour>())if(b.GetType().Name is "BossMeleeDamageAdapter" or "EnemyMeleeDamageAdapter" or "BossAttackSequence")b.enabled=false;
            var boss=new Boss{Object=instance,Lifecycle=life,Controller=Find(instance,"BossPatternController"),Module=Find(instance,"Boss"+kind+"Pattern")};
            Set(boss.Controller,"patternOrder",new[]{kind});Set(boss.Controller,"cooldownSeconds",.1f);Rebind(boss);return boss;
        }

        [UnityTest]
        public IEnumerator ChargeWarningMatchesLongerDash_AndCancelHidesGhosts()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(8,0));var boss=SpawnHunter(BossPatternKind.ChainCharge);
            yield return WaitUntil(()=>HasPatternTelegraph(),3f,"돌진 예고");
            var warning=TelegraphsNamed(PatternTelegraphName).First(t=>t.activeInHierarchy);
            float length=(float)Get(boss.Controller,"MoveSpeed")*(float)Get(boss.Module,"speedMultiplier")*(float)Get(boss.Module,"artRangeScale")*(float)Get(boss.Module,"dashSeconds");
            Assert.That(warning.transform.localScale.y * BossTelegraphScale.ChargeVisibleLength,Is.EqualTo(length).Within(.01f));
            yield return WaitUntil(()=>(int)Get(boss.Module,"DashesStarted")>0,3f,"돌진 시작");yield return null;
            Assert.That(boss.Object.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.name.StartsWith("HunterDashGhost_")),Is.EqualTo(4));
            StopTicking(boss);yield return null;
            Assert.That(boss.Object.GetComponentsInChildren<SpriteRenderer>().Where(r=>r.name.StartsWith("HunterDashGhost_")).All(r=>!r.enabled),Is.True);
        }

        [UnityTest]
        public IEnumerator SpiralHasLargerMatchingCore_LongRange_AndPauseStopsTrail()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(8,0));var boss=SpawnHunter(BossPatternKind.SpiralBarrage);
            yield return WaitUntil(()=>EnemyProjectile2D.LiveCount>0,4f,"나선 탄");
            var shot=Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None).First();
            Assert.That((float)Get(shot,"speed"),Is.EqualTo(7.5f).Within(.001f));
            Assert.That((float)Get(shot,"hitRadius"),Is.EqualTo(.3f).Within(.001f));
            var fx=shot.transform.Find("BossLoopFx");var body=fx.GetComponent<SpriteRenderer>();
            Assert.That(body.sprite.rect.width/body.sprite.pixelsPerUnit*Mathf.Abs(fx.lossyScale.x),Is.EqualTo(.6f).Within(.001f));
            Assert.That(fx.Find("ProjectileHalo").GetComponent<SpriteRenderer>().color.g,Is.EqualTo(1f));
            Assert.That(fx.GetComponentsInChildren<LineRenderer>(),Is.Empty,"나선 탄마다 빈 고리가 겹치지 않는다");
            yield return null;Time.timeScale=0;var ghost=fx.Find("ProjectileTrail_0");var position=ghost.position;
            yield return new WaitForSecondsRealtime(.1f);Assert.That(ghost.position,Is.EqualTo(position));Time.timeScale=1;
            StopTicking(boss);yield return null;Assert.That(EnemyProjectile2D.LiveCount,Is.Zero);
        }

        [UnityTest]
        public IEnumerator CloneWarningUsesLongerDistance_AndBodyRemainsVisible()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(8,0));var boss=SpawnHunter(BossPatternKind.ShadowClone);
            yield return WaitUntil(()=>(int)Get(boss.Module,"SummonedCount")==2,3f,"분신 소환");
            var type=FindType("SoulShift.Integration.BossShadowClone");
            foreach(var clone in Object.FindObjectsByType(type,FindObjectsSortMode.None).Cast<Component>())
                Assert.That(clone.GetComponent<SpriteRenderer>().color.g,Is.GreaterThan(.8f));
            float length=(float)Get(boss.Controller,"MoveSpeed")*(float)Get(boss.Module,"speedMultiplier")*1.25f*(float)Get(boss.Module,"dashSeconds");
            foreach(var warning in TelegraphsNamed(PatternTelegraphName).Where(t=>t.activeInHierarchy))
                Assert.That(warning.transform.localScale.y * BossTelegraphScale.ChargeVisibleLength,Is.EqualTo(length).Within(.01f));
        }

        [UnityTest]
        public IEnumerator BombCoreKeepsTargetRadius_AndArmedHaloDoesNotScaleCollider()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(8,0));var boss=SpawnHunter(BossPatternKind.SoulBomb);
            var type=FindType("SoulShift.Integration.BossSoulOrb");
            yield return WaitUntil(()=>Object.FindObjectsByType(type,FindObjectsSortMode.None).Length==3,3f,"폭탄 소환");
            var orb=Object.FindObjectsByType(type,FindObjectsSortMode.None).Cast<Component>().First();
            var collider=orb.GetComponent<CircleCollider2D>();float radius=collider.radius*orb.transform.lossyScale.x;
            var halo=orb.transform.Find("ProjectileHalo");Assert.That(halo,Is.Not.Null);
            yield return WaitUntil(()=>(bool)Get(orb,"Armed"),7f,"폭발 예고");
            Assert.That(collider.radius*orb.transform.lossyScale.x,Is.EqualTo(radius).Within(.001f));
            Assert.That(halo.GetComponents<Collider2D>(),Is.Empty);
            StopTicking(boss);yield return null;Assert.That(Object.FindObjectsByType(type,FindObjectsSortMode.None).Length,Is.Zero);
        }

        [Test]
        public void TenHunterDedicatedClipsExist()
        {
            foreach(var id in new[]{"chain_charge","soul_absorb","spiral_barrage","shadow_clone","soul_bomb"})
                foreach(var prefix in new[]{"boss.","boss.warning."})Assert.That(Resources.Load<AudioClip>("SoulSfx/"+prefix+id),Is.Not.Null,prefix+id);
        }
    }
}
#endif
