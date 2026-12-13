using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class MageRemainingSkillsTests
    {
        private const string Folder = "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/";
        private static readonly Vector2 Origin = new Vector2(2200f, 2200f);
        private readonly List<GameObject> objects = new List<GameObject>();
        private SkillInventory inventory;
        private MageRemainingSource source;
        private MageWanderingEmbersSkill embers;
        private MageFrostFieldSkill frost;
        private SkillDefinition emberDefinition, frostDefinition;
        [SetUp] public void SetUp()
        {
            var owner = Create("MageRemaining"); owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>(); source = owner.AddComponent<MageRemainingSource>();
            embers = owner.AddComponent<MageWanderingEmbersSkill>(); frost = owner.AddComponent<MageFrostFieldSkill>();
            emberDefinition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Folder + "Skill_MageWanderingEmbers.asset");
            frostDefinition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Folder + "Skill_MageFrostField.asset");
            Assert.That(emberDefinition != null && emberDefinition.IsValid, Is.True);
            Assert.That(frostDefinition != null && frostDefinition.IsValid, Is.True);
            embers.Configure(inventory, source, emberDefinition); frost.Configure(inventory, source, frostDefinition);
            embers.SetTargetLayers(1 << 30); frost.SetTargetLayers(1 << 30);
        }
        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }
        [TestCase(1,30f,1,1f)] [TestCase(2,34.5f,1,1.15f)] [TestCase(3,39f,2,1.3f)]
        [TestCase(4,43.5f,2,1.45f)] [TestCase(5,48f,3,1.6f)]
        public void EmberProfileAndExplosionUseAllLevels(int level, float damage, int count, float radius)
        {
            Own(emberDefinition, level); var target = Target(Vector2.right);
            Physics2D.SyncTransforms(); embers.Step(5f);
            Assert.That(embers.ActiveEmberCount, Is.EqualTo(count));
            Assert.That(Read(emberDefinition,level,"radius"), Is.EqualTo(radius).Within(.0001));
            embers.Step(1f); // #635: 불씨가 플레이어 주변 여러 방향에서 생성되므로 반대편 불씨가 닿을 시간을 준다.
            Assert.That(embers.ActiveEmberCount, Is.Zero);
            Assert.That(target.Hits.Count, Is.EqualTo(count));
            foreach (var hit in target.Hits) Assert.That(hit.Amount, Is.EqualTo(damage).Within(.0001));
        }
        // #429: the player always gets exactly one field, so the legacy fixture's field_count (1/2/3) is ignored.
        [TestCase(1,10f,1,1.5f,3f,.7f)] [TestCase(2,11.5f,1,1.65f,3.5f,.65f)]
        [TestCase(3,13f,1,1.8f,4f,.6f)] [TestCase(4,14.5f,1,1.95f,4.5f,.55f)]
        [TestCase(5,16f,1,2.1f,5f,.5f)]
        public void FrostProfileAndFirstTickUseAllLevels(int level,float damage,int count,float radius,float duration,float multiplier)
        {
            Own(frostDefinition, level);
            var targets = new[] { Target(Vector2.right),Target(Vector2.left),Target(Vector2.up) };
            Physics2D.SyncTransforms(); frost.Step(6f);
            Assert.That(frost.ActiveFieldCount, Is.EqualTo(count));
            Assert.That(Read(frostDefinition,level,"radius"),Is.EqualTo(radius).Within(.0001));
            Assert.That(Read(frostDefinition,level,"duration"),Is.EqualTo(duration).Within(.0001));
            frost.Step(.5f);
            var hits = 0;
            foreach(var target in targets)
            {
                hits += target.Hits.Count;
                foreach(var hit in target.Hits) Assert.That(hit.Amount,Is.EqualTo(damage).Within(.0001));
                foreach(var slow in target.Slows) Assert.That(slow.x,Is.EqualTo(multiplier).Within(.0001));
            }
            Assert.That(hits, Is.GreaterThanOrEqualTo(count));
        }
        [TestCase(false,1)] [TestCase(false,2)] [TestCase(false,3)]
        [TestCase(true,1)] [TestCase(true,2)] [TestCase(true,3)]
        public void ExternalSourceWorksWithoutInventory(bool useFrost,int level)
        {
            source.External = true; source.Level = level;
            var target=Target(Vector2.right); Physics2D.SyncTransforms();
            var skill = useFrost ? (AutoSkillBehaviour)frost : embers;
            skill.Configure(null,source,useFrost ? frostDefinition : emberDefinition);
            skill.Step(useFrost ? 6f : 5f); skill.Step(.5f);
            Assert.That(target.Hits.Count,Is.GreaterThan(0));
            Assert.That(target.Hits[0].Amount,Is.EqualTo((useFrost ? 10f : 30f)*(1+.15f*(level-1))).Within(.001));
        }
        [Test] public void FrostSixTicksThenExpiresAndDoesNotMoveWithTarget()
        {
            Own(frostDefinition,1); var target=Target(Vector2.right); Physics2D.SyncTransforms(); frost.Step(6f);
            Assert.That(frost.GetFieldPosition(0),Is.EqualTo(Origin));
            frost.Step(3f); Assert.That(target.Hits.Count,Is.EqualTo(6));
            Assert.That(frost.ActiveFieldCount,Is.Zero);
            Assert.That(target.Slows,Is.Empty,"A single 3-second catch-up frame outlives every slow window");
        }
        [Test] public void FrostDoesNotFollowTargetAndOnlyHitsInsideField()
        {
            Own(frostDefinition,1); var target=Target(Vector2.right); Physics2D.SyncTransforms(); frost.Step(6f);
            target.transform.position=Origin+Vector2.right*4; Physics2D.SyncTransforms(); frost.Step(.5f);
            Assert.That(target.Hits,Is.Empty); Assert.That(frost.GetFieldPosition(0),Is.EqualTo(Origin));
        }
        [Test] public void MultiColliderIsOneExplosionAndOneFrostTick()
        {
            Own(emberDefinition,1); Own(frostDefinition,1); var target=Target(Vector2.right);
            var child=Create("Extra"); child.layer=30; child.transform.SetParent(target.transform,false);
            child.AddComponent<CircleCollider2D>().radius=.05f;
            Physics2D.SyncTransforms(); embers.Step(5f); frost.Step(6f); embers.Step(.5f); frost.Step(.5f);
            Assert.That(target.Hits.Count,Is.EqualTo(2)); Assert.That(target.Slows.Count,Is.EqualTo(1));
        }
        [Test] public void PauseFreezesActiveEffectsAndResetImmediatelyClearsThem()
        {
            Own(emberDefinition,1); Own(frostDefinition,1); var target=Target(Vector2.right); Physics2D.SyncTransforms();
            embers.Step(5f); frost.Step(6f); source.Running=false; embers.Step(100f); frost.Step(100f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1)); Assert.That(frost.ActiveFieldCount,Is.EqualTo(1)); Assert.That(target.Hits,Is.Empty);
            source.RequestReset(); Assert.That(embers.ActiveEmberCount,Is.Zero); Assert.That(frost.ActiveFieldCount,Is.Zero);
        }
        [Test] public void LossImmediatelyClearsActiveEffects()
        {
            Own(emberDefinition,1); Own(frostDefinition,1); Target(Vector2.right); Physics2D.SyncTransforms();
            embers.Step(5f); frost.Step(6f); inventory.ResetInventory();
            Assert.That(embers.ActiveEmberCount,Is.Zero); Assert.That(frost.ActiveFieldCount,Is.Zero);
        }
        [TestCase(false)] [TestCase(true)] public void ResetDuringFirstDamageAbortsOtherTargets(bool useFrost)
        {
            var definition=useFrost ? frostDefinition : emberDefinition; Own(definition,1);
            var first=Target(Vector2.right); var second=Target(Vector2.right*1.25f);
            first.OnHit=source.RequestReset; Physics2D.SyncTransforms();
            var skill=useFrost ? (AutoSkillBehaviour)frost : embers; skill.Step(useFrost ? 6f : 5f);
            Assert.DoesNotThrow(()=>skill.Step(.5f)); Assert.That(first.Hits.Count,Is.EqualTo(1)); Assert.That(second.Hits,Is.Empty);
        }
        [Test] public void WanderingEmberExpiresWithoutExplodingWhenNoTargetExists()
        {
            Own(emberDefinition,1); embers.Step(5f); embers.Step(4f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            embers.Step(2f); // first batch expires; scheduler is allowed to create a fresh batch.
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            // #635: 새 불씨는 플레이어 위치가 아니라 플레이어 "주변"에 생성된다(임시값 wanderRadius 0.75).
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),Origin),Is.EqualTo(.75f).Within(.001f));
        }
        [Test] public void EmberExplodesOnlyWithinAreaAndDisappearsAtMapBoundary()
        {
            Own(emberDefinition,1); source.Area=new Rect(Origin-Vector2.one,new Vector2(1.5f,1.5f));
            var outside=Target(Vector2.right*.75f); outside.GetComponent<CircleCollider2D>().radius=.4f;
            Physics2D.SyncTransforms(); embers.Step(5f);
            // #635: 불씨는 따라다니는 동안 영역 안에 머문다. 영역이 줄어 불씨가 밖에 놓이면 폭발 없이 사라진다.
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            source.Area=new Rect(Origin-Vector2.one*3,new Vector2(1f,1f)); embers.Step(.1f);
            Assert.That(outside.Hits,Is.Empty); Assert.That(embers.ActiveEmberCount,Is.Zero);
        }
        [Test] public void EmberSpawnsAroundPlayerAndFollowsWhilePlayerMoves()
        {
            Own(emberDefinition,1); embers.Step(5f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),Origin),Is.EqualTo(.75f).Within(.001f));
            for (var i=0;i<20;i++)
            {
                source.transform.position+=Vector3.right*.2f; embers.Step(.1f);
                Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
                // 임시값: 따라가는 최대 거리 3 안에서, 대상이 없으면 플레이어와 함께 이동한다.
                Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.LessThanOrEqualTo(3f+.001f));
            }
            Assert.That(embers.GetEmberPosition(0).x,Is.GreaterThan(Origin.x+2f),"4 units walked: ember must not stay at its spawn point");
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.LessThanOrEqualTo(1.5f));
        }
        [Test] public void EmberFarFromPlayerIsPulledBackWithinFollowDistance()
        {
            Own(emberDefinition,1); embers.Step(5f);
            source.transform.position+=Vector3.right*50f; embers.Step(.1f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.LessThanOrEqualTo(3f+.001f));
        }
        [Test] public void EmberStaysAliveWhenFollowingPlayerAtPlayableAreaEdge()
        {
            Own(emberDefinition,1); source.Area=new Rect(Origin-Vector2.one*2,Vector2.one*4);
            source.transform.position=Origin+Vector2.right*2f; // 플레이어가 오른쪽 벽에 닿아 있다.
            embers.Step(5f); embers.Step(3f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(MageEffectUtilityInside(source.Area.Value,embers.GetEmberPosition(0)),Is.True);
        }
        // PR #664 리뷰 [P2]: 목적지가 영역 경계에 맞춰지므로 공전 도중 경계에 "도착"해도 불씨를 제거하면 안 된다.
        // 한 번에 3초를 건너뛰면 중간 경로를 놓치므로 1/60초씩 여러 초 진행한다(수명 6초 + 재생성 구간 포함 12초).
        [TestCase(2f,0f)] [TestCase(2f,2f)] [TestCase(-2f,0f)] [TestCase(0f,-2f)] [TestCase(0f,2f)]
        public void EmberOrbitingAlongPlayableAreaEdgeSurvivesWithSmallFrames(float x,float y)
        {
            Own(emberDefinition,1); source.Area=new Rect(Origin-Vector2.one*2,Vector2.one*4);
            source.transform.position=Origin+new Vector2(x,y);
            var interval=Read(emberDefinition,1,"interval");
            var frame=1f/60f; var elapsed=0f; var cast=false;
            for (var i=0;i<720;i++)
            {
                embers.Step(frame); elapsed+=frame;
                if (embers.ActiveEmberCount>0) cast=true;
                // 첫 생성 뒤에는 수명이 겹치는 재생성 덕분에 항상 1개 이상 살아 있어야 한다. 도중 제거되면 0이 된다.
                if (cast) Assert.That(embers.ActiveEmberCount,Is.GreaterThan(0),$"ember vanished at t={elapsed:F2}s (interval {interval})");
            }
            Assert.That(cast,Is.True);
        }
        [Test] public void EmberChasingTargetIsRemovedWithoutExplodingWhenMapBoundaryBlocksIt()
        {
            var layer=LayerMask.NameToLayer("MapBoundary"); Assert.That(layer,Is.GreaterThanOrEqualTo(0),"MapBoundary layer must exist");
            Own(emberDefinition,1); var target=Target(Vector2.right*4f);
            var wall=Create("BoundaryWall"); wall.layer=layer; wall.transform.position=Origin+Vector2.right*2f;
            wall.AddComponent<BoxCollider2D>().size=new Vector2(.1f,8f);
            // 대상까지 직선 경로(불씨 x≈0.75 → 대상 x=4) 중간 x=2에 MapBoundary 벽이 있다.
            Physics2D.SyncTransforms(); embers.Step(5f); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            embers.Step(2f);
            Assert.That(target.Hits,Is.Empty,"explosion must not pass through the boundary");
            Assert.That(embers.ActiveEmberCount,Is.Zero,"chasing ember blocked by MapBoundary is removed (existing behaviour)");
        }
        // 발견 반경 5는 불씨 위치가 아니라 소유자 위치 기준이다.
        [Test] public void EmberDoesNotDiscoverTargetOutsideOwnerRadiusEvenWhenEmberIsNear()
        {
            Own(emberDefinition,1); embers.Step(5f);
            source.transform.position=Origin+Vector2.left*3f; // 불씨는 원래 자리 근처에 남고 소유자만 멀어진다.
            var target=Target(Vector2.right*2.5f); Physics2D.SyncTransforms();
            // 불씨→대상은 약 2.5~3.25이지만 소유자→대상은 5.5로 반경 5 밖이다.
            for (var i=0;i<5;i++) embers.Step(.1f);
            Assert.That(target.Hits,Is.Empty); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.LessThanOrEqualTo(3f+.001f));
        }
        [Test] public void EmberGivesUpChaseWhenTargetLeavesOwnerRadiusAndReturnsToOwner()
        {
            Own(emberDefinition,1); var target=Target(Vector2.right*4.5f); Physics2D.SyncTransforms();
            embers.Step(5f); embers.Step(.5f);
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1)); Assert.That(target.Hits,Is.Empty);
            Assert.That(embers.GetEmberPosition(0).x,Is.GreaterThan(Origin.x+1.5f),"ember was flying toward the target");
            target.transform.position=Origin+Vector2.right*9f; Physics2D.SyncTransforms(); // 반경 밖으로 이탈
            for (var i=0;i<10;i++) embers.Step(.2f);
            Assert.That(target.Hits,Is.Empty); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),Origin),Is.LessThanOrEqualTo(.75f+.01f),"ember returned to orbiting the owner");
        }
        // 적 마법사(Enemy_Mage)도 같은 스킬을 쓴다. 적 불씨는 적 마법사를 따라다니고 플레이어를 발견하면 날아간다(의도된 동작).
        [Test] public void EnemyOwnedEmberFollowsOwnerAndFliesAtPlayerWithinOwnerRadius()
        {
            source.External=true; source.Level=1; embers.Configure(null,source,emberDefinition);
            embers.Step(5f); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            for (var i=0;i<20;i++)
            {
                source.transform.position+=Vector3.right*.25f; embers.Step(.1f); // 적 마법사가 이동한다.
                Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.LessThanOrEqualTo(3f+.001f));
            }
            var enemy=(Vector2)source.transform.position;
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),enemy),Is.LessThanOrEqualTo(1.5f));
            var player=Target(enemy-(Vector2)Origin+Vector2.up*4f); Physics2D.SyncTransforms(); // 플레이어(대상 레이어)가 적 기준 반경 5 안에 들어온다.
            embers.Step(2f);
            Assert.That(player.Hits.Count,Is.EqualTo(1)); Assert.That(embers.ActiveEmberCount,Is.Zero);
        }
        [Test] public void EmberDetectsFarTargetAtSearchRadiusFliesHitsAndDisappearsThenRespawnsAroundPlayerEachCooldown()
        {
            Own(emberDefinition,1); var interval=Read(emberDefinition,1,"interval");
            var target=Target(Vector2.right*4.8f); Physics2D.SyncTransforms();
            embers.Step(interval); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(target.Hits,Is.Empty,"cast itself must not damage");
            embers.Step(2f); // 5 안에서 발견 → 날아가 타격 → 소멸
            Assert.That(target.Hits.Count,Is.EqualTo(1)); Assert.That(embers.ActiveEmberCount,Is.Zero);
            source.transform.position=Origin+Vector2.up*3f; Physics2D.SyncTransforms();
            embers.Step(interval-2f); // 쿨타임이 돌아오면 이동한 플레이어 주변에 새로 생성
            Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),source.transform.position),Is.EqualTo(.75f).Within(.001f));
        }
        [Test] public void EmberIgnoresTargetBeyondSearchRadiusAndKeepsFollowing()
        {
            Own(emberDefinition,1); var target=Target(Vector2.right*7f); Physics2D.SyncTransforms();
            embers.Step(5f); embers.Step(.5f);
            Assert.That(target.Hits,Is.Empty); Assert.That(embers.ActiveEmberCount,Is.EqualTo(1));
            Assert.That(Vector2.Distance(embers.GetEmberPosition(0),Origin),Is.LessThanOrEqualTo(.75f+.001f));
        }
        private static bool MageEffectUtilityInside(Rect area,Vector2 p)=>p.x>=area.xMin&&p.x<=area.xMax&&p.y>=area.yMin&&p.y<=area.yMax;
        [Test] public void FrostSkipsTargetsOutsideAreaEveryTick()
        {
            Own(frostDefinition,1); source.Area=new Rect(Origin-Vector2.one,Vector2.one*2);
            var outside=Target(Vector2.right*1.2f); var inside=Target(Vector2.left*.5f);
            Physics2D.SyncTransforms(); frost.Step(6f); Assert.That(frost.GetFieldPosition(0),Is.EqualTo(Origin));
            inside.transform.position=Origin+Vector2.left*1.1f; Physics2D.SyncTransforms(); frost.Step(.5f);
            Assert.That(outside.Hits,Is.Empty); Assert.That(inside.Hits,Is.Empty);
        }
        [Test] public void FrostAcceptsRejectedSlowWithoutLosingDamage()
        {
            Own(frostDefinition,1); var target=Target(Vector2.right);
            var receiver=target.GetComponent<MageRemainingTarget>(); // fixture has a receiver; rejection must be equally optional.
            receiver.AcceptSlow=false; Physics2D.SyncTransforms(); frost.Step(6f); frost.Step(.5f);
            Assert.That(target.Hits.Count,Is.EqualTo(1)); Assert.That(target.Slows,Is.Empty);
        }
        [Test] public void ExistingEffectsSnapshotLevelWhileNewCastUsesCurrentLevel()
        {
            Own(frostDefinition,1); var target=Target(Vector2.right); Physics2D.SyncTransforms(); frost.Step(6f);
            inventory.Acquire(frostDefinition, out _); frost.Step(.5f);
            Assert.That(target.Hits[0].Amount,Is.EqualTo(10f));
        }
        [Test] public void FrostDamagesTargetWithoutSlowAdapter()
        {
            Own(frostDefinition,1);var obj=Create("NoSlowAdapter");obj.layer=30;obj.transform.position=Origin+Vector2.right;
            obj.AddComponent<CircleCollider2D>().radius=.05f;var target=obj.AddComponent<MageChainTestTarget>();
            Physics2D.SyncTransforms();frost.Step(6f);frost.Step(.5f);Assert.That(target.Hits.Count,Is.EqualTo(1));
        }
        [Test] public void FrostResetFromSlowCallbackAbortsRemainingTargets()
        {
            Own(frostDefinition,1);var first=Target(Vector2.right);var second=Target(Vector2.right*1.25f);
            first.OnSlow=source.RequestReset;Physics2D.SyncTransforms();frost.Step(6);Assert.DoesNotThrow(()=>frost.Step(.5f));
            Assert.That(first.Slows.Count,Is.EqualTo(1));Assert.That(second.Hits,Is.Empty);Assert.That(frost.ActiveFieldCount,Is.Zero);
        }
        [Test] public void EmberHomingSweepExplodesOnTargetCrossedByLongFrame()
        {
            Own(emberDefinition,1);var target=Target(Vector2.right*4);Physics2D.SyncTransforms();embers.Step(5);
            embers.Step(2);Assert.That(target.Hits.Count,Is.EqualTo(1));Assert.That(embers.ActiveEmberCount,Is.Zero);
        }
        [Test] public void FrostFieldCountStaysOneAtEveryLevel()
        {
            Own(frostDefinition,5);var first=Target(Vector2.right);var second=Target(Vector2.right*1.25f);
            Physics2D.SyncTransforms();frost.Step(6);Assert.That(frost.ActiveFieldCount,Is.EqualTo(1));frost.Step(.5f);
            Assert.That(first.Hits.Count,Is.EqualTo(1));Assert.That(second.Hits.Count,Is.EqualTo(1));
            Assert.That(first.Hits[0].Amount,Is.EqualTo(16));
        }
        [Test] public void PlayerFrostCastsAtOwnPositionEvenWithoutTargets()
        {
            Own(frostDefinition,1);frost.Step(6);
            Assert.That(frost.ActiveFieldCount,Is.EqualTo(1));Assert.That(frost.GetFieldPosition(0),Is.EqualTo(Origin));
        }
        [Test] public void PlayerFrostStaysWhereCastWhenPlayerMoves()
        {
            Own(frostDefinition,1);var target=Target(Vector2.zero);Physics2D.SyncTransforms();frost.Step(6);
            source.transform.position=Origin+Vector2.right*5;Physics2D.SyncTransforms();frost.Step(.5f);
            Assert.That(frost.GetFieldPosition(0),Is.EqualTo(Origin));Assert.That(target.Hits.Count,Is.EqualTo(1));
            Assert.That(frost.ActiveFieldCount,Is.EqualTo(1),"Field must not be recreated at the new position");
        }
        [Test] public void PlayerFrostDoesNotCastWhenPlayerIsOutsidePlayableArea()
        {
            Own(frostDefinition,1);source.Area=new Rect(Origin+Vector2.one*10,Vector2.one);frost.Step(6);
            Assert.That(frost.ActiveFieldCount,Is.Zero);
        }
        [Test] public void ProductionFrostRadiusGrowsFrom2Point5ToFourWithOneField()
        {
            var production=UnityEditor.AssetDatabase.LoadAssetAtPath<SkillDefinition>(Folder+"Skill_MageFrostField.asset");
            Assert.That(production,Is.Not.Null);
            for(var level=1;level<=SkillDefinition.MaxLevel;level++)
            {
                var expected=2.5f+(level-1)*1.5f/9f;
                Assert.That(Read(production,level,"radius"),Is.EqualTo(expected).Within(.001f),"level "+level);
                Assert.That(Read(production,level,"duration"),Is.LessThan(Read(production,level,"interval")),"fields must not overlap");
            }
        }
        [Test] public void FrostCatchUpToExpiryDoesNotRequestHistoricalSlows()
        {
            Own(frostDefinition,1);var target=Target(Vector2.right);Physics2D.SyncTransforms();frost.Step(6);
            frost.Step(3f);
            Assert.That(target.Hits.Count,Is.EqualTo(6));Assert.That(frost.ActiveFieldCount,Is.Zero);
            Assert.That(target.Slows,Is.Empty,"All catch-up slow windows already ended by this frame");
        }
        [Test] public void FrostCatchUpNearExpiryRequestsOnlyRemainingSlowWindow()
        {
            Own(frostDefinition,1);var target=Target(Vector2.right);Physics2D.SyncTransforms();frost.Step(6);
            frost.Step(2.9f);
            Assert.That(target.Hits.Count,Is.EqualTo(5));Assert.That(target.Slows.Count,Is.EqualTo(1));
            Assert.That(target.Slows[0].y,Is.EqualTo(.1f).Within(.00001f));
        }
        private void Own(SkillDefinition definition,int level)=>Assert.That(inventory.TryStore(definition,level,out _),Is.True);
        private static float Read(SkillDefinition definition,int level,string key)
        {
            Assert.That(definition.TryGetLevelData(level,out var data),Is.True);
            foreach(var effect in data.Effects) if(effect.EffectId==key)return effect.Value;
            Assert.Fail(key); return 0;
        }
        private GameObject Create(string name){var obj=new GameObject(name);objects.Add(obj);return obj;}
        private MageRemainingTarget Target(Vector2 offset)
        {
            var obj=Create("MageTarget");obj.layer=30;obj.transform.position=Origin+offset;
            obj.AddComponent<CircleCollider2D>().radius=.05f;return obj.AddComponent<MageRemainingTarget>();
        }
    }
    public sealed class MageRemainingSource : AutoSkillSource
    {
        public bool Running=true,External;public int Level=1;public Rect? Area;
        public override bool CanSimulate=>Running;public override bool UsesExternalSkillLevel=>External;
        public override bool TryGetSkillLevel(out int level){level=Level;return level>=1&&level<=3;}
        public override bool TryGetPlayableArea(out Rect area){area=Area??default;return Area.HasValue;}
    }
    public sealed class MageRemainingTarget : MonoBehaviour, IDamageable, ISkillSlowReceiver
    {
        public bool Alive=true,AcceptSlow=true;public Action OnHit,OnSlow;
        public readonly List<DamageInfo> Hits=new List<DamageInfo>();public readonly List<Vector2> Slows=new List<Vector2>();
        public bool IsAlive=>Alive;public float CurrentHealth=>Alive?1000f:0f;public float MaxHealth=>1000f;
        public bool TryTakeDamage(DamageInfo damage){if(!Alive||!damage.IsValid)return false;Hits.Add(damage);OnHit?.Invoke();return true;}
        public bool TryApplySkillSlow(float multiplier,float seconds,GameObject source){if(!AcceptSlow)return false;Slows.Add(new Vector2(multiplier,seconds));OnSlow?.Invoke();return true;}
    }
}
