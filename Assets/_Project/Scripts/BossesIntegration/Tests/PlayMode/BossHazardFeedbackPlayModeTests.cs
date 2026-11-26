#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossHazardFeedbackPlayModeTests : ExecutionerPatternTestBase
    {
        private const string Art = "Assets/_Project/Art/BossSkillVfx/EnvironmentHazards_v1/";
        private static Type FxType => FindType("SoulShift.Player.BossHazardVfxInstance");
        private static UnityEngine.Object Library => Resources.Load("BossHazardVfxLibrary", FindType("SoulShift.Player.BossHazardVfxLibrary"));

        [Test]
        public void ProductionRangeAssetsIncreaseOnlyFurnaceRadiusAndRiftLength()
        {
            var fire=UnityEditor.AssetDatabase.LoadAssetAtPath<BossHazardSettings>("Assets/_Project/Data/Bosses/BossHazard_Mid1.asset");
            var beam=UnityEditor.AssetDatabase.LoadAssetAtPath<BossHazardSettings>("Assets/_Project/Data/Bosses/BossHazard_Mid2.asset");
            var rift=UnityEditor.AssetDatabase.LoadAssetAtPath<BossHazardSettings>("Assets/_Project/Data/Bosses/BossHazard_Final.asset");
            // 배율 값(artRangeScale)은 B가 조정할 수 있으므로 값 자체가 아니라 "화로 반경·균열 길이에만 배율이 곱해진다"는 관계를 검사한다.
            Assert.That(fire.ArtRangeScale,Is.GreaterThanOrEqualTo(1f));Assert.That(rift.ArtRangeScale,Is.GreaterThanOrEqualTo(1f));
            Assert.That(fire.Radius,Is.EqualTo(1.5f*fire.ArtRangeScale).Within(.001f),"화로 반경 = 기본 1.5 × 배율");
            Assert.That(rift.Length,Is.EqualTo(10f*rift.ArtRangeScale).Within(.001f),"균열 길이 = 기본 10 × 배율");
            Assert.That(beam.Length,Is.EqualTo(24f),"감시 광선은 배율을 받지 않는다");Assert.That(beam.Width,Is.EqualTo(1.5f));Assert.That(rift.Width,Is.EqualTo(1.5f));
            foreach(var setting in new[]{fire,beam,rift})Assert.That(setting.IntervalSeconds,Is.EqualTo(3f));
            var custom=ScriptableObject.CreateInstance<BossHazardSettings>();
            try { custom.ConfigureProposal(0);Assert.That(custom.Radius,Is.EqualTo(1.5f),"새 미지정 설정에는 제작 배율을 강제하지 않는다"); }
            finally { Object.DestroyImmediate(custom); }
        }

        [Test]
        public void LibraryUsesExistingSpritesAndFrameContracts_AndSixDedicatedClipsExist()
        {
            var library=Library;Assert.That(library,Is.Not.Null);
            foreach(var spec in new[]{("furnace","FurnaceFlame_v1.png",8,128,128),("beam","WatchBeamTile_v1.png",6,256,48),("rift","SoulRift_v1.png",6,48,320)})
            {
                var frames=(Sprite[])Get(library,spec.Item1);Assert.That(frames.Length,Is.EqualTo(spec.Item3));
                foreach(var frame in frames)
                {
                    Assert.That(UnityEditor.AssetDatabase.GetAssetPath(frame),Is.EqualTo(Art+spec.Item2));
                    Assert.That(frame.rect.size,Is.EqualTo(new Vector2(spec.Item4,spec.Item5)));
                    Assert.That(frame.pixelsPerUnit,Is.EqualTo(32));Assert.That(frame.texture.filterMode,Is.EqualTo(FilterMode.Point));
                    if(spec.Item1=="rift")Assert.That(frame.pivot,Is.EqualTo(new Vector2(24,0)));
                }
            }
            foreach(var key in new[]{"furnace","watch_beam","soul_rift"})foreach(var prefix in new[]{"hazard.","hazard.warning."})
                Assert.That(Resources.Load<AudioClip>("SoulSfx/"+prefix+key),Is.Not.Null,prefix+key);
        }

        [UnityTest]
        public IEnumerator VfxBoundsMatchAllShapes_EndCapsStayInside_AndPauseFreezesFrames()
        {
            yield return CreateFlow();var owner=new GameObject("VfxOwner");spawned.Add(owner);
            foreach(var shape in new[]{new BossHazardShape(BossHazardKind.Circle,Vector2.zero,Vector2.right,2,0,0),new BossHazardShape(BossHazardKind.Band,new Vector2(2,0),Vector2.right,0,24,1.5f),new BossHazardShape(BossHazardKind.Rift,new Vector2(2,0),Vector2.right,0,13,1.5f)})
            {
                var fx=(Component)FxType.GetMethod("Create").Invoke(null,new object[]{Library,shape,owner});spawned.Add(fx.gameObject);yield return null;
                var body=(SpriteRenderer)Get(fx,"Body");
                Assert.That(Vector2.Distance(body.bounds.center,shape.Center),Is.LessThan(.005f),shape.Kind+" 표시 중심");
                Assert.That(body.bounds.size.x,Is.EqualTo(shape.Kind==BossHazardKind.Circle?4f:shape.Length).Within(.005f));
                Assert.That(body.bounds.size.y,Is.EqualTo(shape.Kind==BossHazardKind.Circle?4f:shape.Width).Within(.005f));
                Assert.That(fx.GetComponentsInChildren<Collider2D>(),Is.Empty,"표시에는 중복 피해 판정이 없다");
                if(shape.Kind==BossHazardKind.Band)foreach(var cap in fx.GetComponentsInChildren<SpriteRenderer>().Where(r=>r!=body))
                { Assert.That(cap.bounds.min.x,Is.GreaterThanOrEqualTo(shape.Center.x-shape.Length*.5f-.001f));Assert.That(cap.bounds.max.x,Is.LessThanOrEqualTo(shape.Center.x+shape.Length*.5f+.001f)); }
                if(shape.Kind==BossHazardKind.Circle)
                { var rim=fx.GetComponentInChildren<LineRenderer>();Assert.That(rim.GetPosition(0).magnitude+rim.startWidth*.5f,Is.EqualTo(2f).Within(.001f)); }
                if(shape.Kind==BossHazardKind.Band)
                {
                    yield return new WaitForSeconds(.08f);
                    Assert.That((int)Get(fx,"CurrentFrame"),Is.GreaterThan(0));
                    Assert.That(body.size.x,Is.EqualTo(shape.Length).Within(.001f),"프레임 전환 뒤에도 타일 길이를 유지한다");
                }
                int frame=(int)Get(fx,"CurrentFrame");Time.timeScale=0;yield return new WaitForSecondsRealtime(.1f);Assert.That((int)Get(fx,"CurrentFrame"),Is.EqualTo(frame));Time.timeScale=1;
                FxType.GetMethod("Remove").Invoke(fx,null);yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ActualMissStillCreatesVfxAndBothSounds_StopAllClearsVfxAndVoices()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(6,0));
            foreach(var b in player.GetComponentsInChildren<MonoBehaviour>())if(b.GetType().Name.Contains("AutoAttack")||b.GetType().Name=="PlayerMovement")b.enabled=false;
            var bankType=FindType("SoulShift.Player.SoulSfx");var bank=(Component)Object.FindFirstObjectByType(bankType);
            if(bank==null){var bankGo=new GameObject("HazardSoundBank");spawned.Add(bankGo);bank=bankGo.AddComponent(bankType);}
            bankType.GetMethod("StopAll").Invoke(bank,null);var accepted=new List<string>();Action<string> onAccepted=id=>accepted.Add(id);bankType.GetEvent("Accepted").AddEventHandler(null,onAccepted);
            var settings=ScriptableObject.CreateInstance<BossHazardSettings>();settings.Configure(0,"miss",BossHazardKind.Circle,.1f,.1f,2,.5f,2,8,1.5f,24);
            try
            {
                var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab");var def=UnityEditor.AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_Mid1.asset");
                var boss=Object.Instantiate(prefab);spawned.Add(boss);Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(def.Enemy,player.transform),Is.True);
                foreach(var b in boss.GetComponents<MonoBehaviour>())if(b.GetType().Name is "EnemyBrain2D" or "BossPatternController" or "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence")b.enabled=false;
                var boundsGo=new GameObject("HazardBounds");spawned.Add(boundsGo);var bounds=boundsGo.AddComponent(FindType("SoulShift.Core.MapBounds"));bounds.GetType().GetMethod("Configure").Invoke(bounds,new object[]{new Rect(-20,-20,40,40),new Rect(-18,-18,36,36)});
                var directorGo=new GameObject("HazardDirector");spawned.Add(directorGo);var director=directorGo.AddComponent(FindType("SoulShift.Bosses.BossEnvironmentHazardDirector"));
                Assert.That(directorGo.GetComponent(FindType("SoulShift.Player.BossHazardFeedback")),Is.Not.Null,"Scene/Prefab 없이 자동 연결");
                Set(director,"mapBounds",bounds);Set(director,"player",PlayerState());Set(director,"settings",new[]{settings});
                Set(director,"areaTelegraphPrefab",UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab"));
                int resolved=0;bool hit=true;director.GetType().GetEvent("HazardResolved").AddEventHandler(director,(Action<int,BossHazardShape,bool>)((i,s,h)=>{if(resolved++==0)hit=h;}));
                // 범위는 BeginFor 때가 아니라 예고 간격이 지난 뒤 그 순간의 플레이어 위치(6,0) 근처에 정해진다.
                // 그래서 예고가 생기는 순간 멀리 보내야 난수와 상관없이 빗나간다. 보간(Interpolate) 바디라 바디 위치도 함께 옮긴다(MovePlayer).
                director.GetType().GetEvent("HazardTelegraphed").AddEventHandler(director,(Action<int,BossHazardShape>)((i,s)=>MovePlayer(new Vector2(-17,17))));
                director.GetType().GetMethod("BeginFor").Invoke(director,new object[]{0,boss});
                yield return WaitUntil(()=>resolved>0,3f,"실제 환경 판정");
                Assert.That(hit,Is.False,"빗나간 실제 범위도 연출한다");Assert.That(Object.FindObjectsByType(FxType,FindObjectsSortMode.None).Length,Is.GreaterThan(0));
                Assert.That(accepted,Does.Contain("hazard.warning.furnace"));Assert.That(accepted,Does.Contain("hazard.furnace"));
                director.GetType().GetMethod("StopAll").Invoke(director,null);yield return null;
                Assert.That(Object.FindObjectsByType(FxType,FindObjectsSortMode.None).Length,Is.Zero);
                var voices=(AudioSource[])Get(bank,"voices");var ids=(string[])Get(bank,"voiceIds");
                // voiceIds는 최근 재생 이력으로 남는다. 실제 재생 중인 음원이 없는지 검사한다.
                Assert.That(Enumerable.Range(0,voices.Length).Any(i=>voices[i].isPlaying&&ids[i]!=null&&ids[i].StartsWith("hazard.",StringComparison.Ordinal)),Is.False);
            }
            finally { bankType.GetEvent("Accepted").RemoveEventHandler(null,onAccepted);Object.Destroy(settings); }
        }
    }
}
#endif
