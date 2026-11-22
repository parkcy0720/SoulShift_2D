#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace SoulShift.Bosses.Tests
{
    /// <summary>사용자가 승인한 v2 크기를 실제 프리팹에서 확인한다. 기존 전투 시험의 고정 입력과 별개다.</summary>
    public sealed class BossWardenArtV2PlayModeTests : ExecutionerPatternTestBase
    {
        [UnityTest]
        public IEnumerator Pull_HitsBeyondOldSixUnitRange_WithVisibleHook()
        {
            yield return CreateFlow(); CreatePlayer(new Vector2(8, 0));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[]{BossPatternKind.ChainPull}, "BossChainPullPattern");
            Rebind(boss);
            Assert.That((float)Get(boss.Module, "EffectiveChainRange"), Is.EqualTo(9f));
            yield return WaitUntil(() => (bool)Get(boss.Module, "DidPull"), 6f, "이전 사거리 밖 8유닛에서 적중");
            var chain = ChainVisuals()[0];
            Assert.That(chain.GetComponent<LineRenderer>().startWidth, Is.EqualTo(.6f).Within(.001f));
            Assert.That(chain.transform.Find("ChainHook").GetComponent<SpriteRenderer>().enabled, Is.True);
            var hook = chain.transform.Find("ChainHook").GetComponent<SpriteRenderer>();
            Assert.That(hook.transform.localScale.x * hook.sprite.bounds.size.x,
                Is.EqualTo(chain.GetComponent<LineRenderer>().startWidth * 3f).Within(.001f), "갈고리는 사슬 굵기의 3배 길이");
        }

        [UnityTest]
        public IEnumerator Sweep_RadiusAndVisibleEndMatchLargerRange()
        {
            yield return CreateFlow(); CreatePlayer(new Vector2(8, 0));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[]{BossPatternKind.ChainSweep}, "BossChainSweepPattern");
            Rebind(boss);
            Assert.That((float)Get(boss.Module, "Length"), Is.EqualTo(6.75f));
            Assert.That((float)Get(boss.Module, "WarningRadius"), Is.EqualTo(7.15f).Within(.001f), "사슬 반폭까지 예고");
            yield return WaitUntil(() => boss.Started.Count > 0, 5f, "회전 범위 예고");
            Assert.That(TelegraphsNamed(PatternTelegraphName)[0].transform.localScale.x,
                Is.EqualTo(7.15f / 1.375f).Within(.001f), "실제 바깥 판정과 같은 예고 크기");
            yield return WaitUntil(() => HasChainVisual(), 5f, "회전 사슬 생성");
            var line = ChainVisuals()[0].GetComponent<LineRenderer>();
            var visual = line.GetComponent(FindType("SoulShift.Integration.BossChainVisual"));
            Assert.That(Vector2.Distance((Vector2)Get(visual,"From"), (Vector2)Get(visual,"To")), Is.EqualTo(6.75f).Within(.01f));
            Assert.That(Vector3.Distance(line.GetPosition(0), line.GetPosition(1)), Is.LessThan(6.75f), "사슬은 갈고리 안쪽을 관통하지 않는다");
            Assert.That(line.transform.Find("ChainHook").GetComponent<SpriteRenderer>().sprite, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Fence_HasRoomForBossAndPlayer_AndCancelsColliders()
        {
            yield return CreateFlow(); CreatePlayer(new Vector2(4, 0));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[]{BossPatternKind.ChainFence}, "BossChainFencePattern");
            Rebind(boss);
            yield return WaitUntil(() => (bool)Get(boss.Module, "IsFenceActive"), 5f, "가두기 생성");
            float radius=(float)Get(boss.Module,"Radius"), thickness=(float)Get(boss.Module,"Thickness");
            var center=(Vector2)Get(boss.Module,"FenceCenter");
            Assert.That(radius,Is.EqualTo(5.25f));
            var texture=Resources.Load<Texture2D>("BossChainLink_v1");
            var fence=TelegraphsNamed("BossChainFence")[0];
            foreach(var segment in fence.GetComponentsInChildren<LineRenderer>())
                Assert.That(segment.sharedMaterial.mainTexture,Is.SameAs(texture),"가두기도 같은 단조 사슬 이미지 사용");
            Assert.That(Vector2.Distance(boss.Object.transform.position,center),Is.LessThan(radius-thickness*.5f));
            StopTicking(boss); yield return null;
            Assert.That(TelegraphsNamed("BossChainFence").Length,Is.Zero);
        }

        [UnityTest]
        public IEnumerator March_KeepsPathWarning_RemovesIndividualCircles_AndUsesLargerHits()
        {
            yield return CreateFlow(); CreatePlayer(new Vector2(4,0));
            var boss=SpawnBoss(Vector2.zero,player.transform,new[]{BossPatternKind.ChainMarch},"BossChainMarchPattern");Rebind(boss);
            Assert.That((float)Get(boss.Module,"ImpactRadius"),Is.EqualTo(1.5f));
            yield return WaitUntil(()=>boss.Started.Count>0,5f,"진군 예고");
            Assert.That(HasPatternTelegraph(),Is.True,"경로 방향 예고는 유지");
            Assert.That((int)Get(boss.Controller,"ExtraTelegraphCount"),Is.Zero,"개별 원 예고 없음");
            yield return WaitUntil(()=>boss.Activated.Count>0,5f,"진군 시작");
            Assert.That((int)Get(boss.Controller,"ExtraTelegraphCount"),Is.Zero,"원형 잔광 없음");
        }

        [Test]
        public void TenDedicatedClips_AreReadyWithoutChangingBindingCode()
        {
            foreach(var id in new[]{"chain_pull","chain_sweep","ground_slam","chain_fence","chain_march"})
                foreach(var prefix in new[]{"boss.","boss.warning."})
                    Assert.That(Resources.Load<AudioClip>("SoulSfx/"+prefix+id),Is.Not.Null,prefix+id);
        }
    }
}
#endif
