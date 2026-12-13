#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Bosses;
using SoulShift.Bosses.Tests;
using SoulShift.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;

namespace SoulShift.Player.ArtTests
{
    public sealed class BossAddedActionPresentationTests : ExecutionerPatternTestBase
    {
        private static object Call(object target,string name,params object[] args)=>target.GetType().GetMethods(Any).Single(m=>m.Name==name && m.GetParameters().Length==args.Length).Invoke(target,args);
        [SetUp] public void ResetReversal()=>PlayerInputReversal.ResetAllForTests();
        [TearDown] public void ClearReversal()=>PlayerInputReversal.ResetAllForTests();

        [Test] public void LibraryLoadsAllNewFramesAndExistingEightWayScythePoses()
        {
            var library=Resources.Load("BossAddedActionLibrary");Assert.That(library,Is.Not.Null);
            foreach(var pair in new[]{("leapImpact",8),("mapFlash",6),("hunterRaise",24),("hunterPortal",12)})
            {
                var frames=(Sprite[])Get(library,pair.Item1);Assert.That(frames.Length,Is.EqualTo(pair.Item2));
                Assert.That(frames.All(f=>f!=null && f.pixelsPerUnit==32f && f.texture.filterMode==FilterMode.Point),Is.True,pair.Item1);
            }
            foreach(var id in new[]{"boss.leap_landing","boss.action.input_reversal","boss.action.map_raise","boss.action.map_flash","boss.action.map_spread"})
                Assert.That(Resources.Load<AudioClip>("SoulSfx/"+id),Is.Not.Null,id);
            Assert.That(Resources.Load<AudioClip>("SoulSfx/boss.action.leap_land"),Is.Null,"착지음은 기존 boss.leap_landing 슬롯 하나만 쓴다");
        }

        [UnityTest] public IEnumerator ReversalPatternShowsFixedWarningAndBurstThenCancelsCleanly()
        {
            yield return CreateFlow();CreatePlayer(new Vector2(5,0));
            var boss=SpawnBoss(Vector2.zero,player.transform,new[]{BossPatternKind.InputReversal},"BossGroundSlamPattern",0.2f);
            var module=boss.Object.AddComponent(FindType("SoulShift.Integration.BossInputReversalPattern"));boss.Module=module;
            Set(module,"telegraphSeconds",0.3f);Set(module,"recoverySeconds",0.3f);Set(module,"minReuseSeconds",0f);Rebind(boss);
            var type=FindType("SoulShift.Player.BossAddedPatternPresentation");
            var visual=boss.Object.GetComponent(type)??boss.Object.AddComponent(type);
            yield return WaitUntil(()=>(bool)Get(visual,"HasReversalWarning"),3f,"A warning symbol");
            var center=(Vector2)Get(module,"Center");MovePlayer(new Vector2(10,0));
            Assert.That((Vector2)Get(module,"Center"),Is.EqualTo(center));
            yield return WaitUntil(()=>(int)Get(visual,"ReversalVfxCount")==1,3f,"actual inversion burst");
            Assert.That(PlayerInputReversal.IsActive,Is.False,"missed player still gets world burst, not status");
            var ring=Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Single(r=>r.name=="InputReversalWave");
            Assert.That((Vector2)ring.transform.position,Is.EqualTo(center));Assert.That(ring.GetComponent<Collider2D>(),Is.Null);
            ((Behaviour)visual).enabled=false;
            Assert.That(ring.gameObject.activeSelf,Is.False,"cancel hides before delayed Destroy");
        }

        [UnityTest] public IEnumerator ReversalStatusSurvivesBodyChangeAndClearsWithStateOrDisable()
        {
            yield return CreateFlow();CreatePlayer(Vector2.zero);
            var type=FindType("SoulShift.Player.InputReversalPresentation");var visual=player.GetComponent(type)??player.AddComponent(type);
            Assert.That(PlayerInputReversal.TryApply(3f),Is.True);Call(visual,"Refresh");Assert.That((bool)Get(visual,"IsShowing"),Is.True);
            var body=AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset");Call(PlayerState(),"EnterBody",body);
            Call(visual,"Refresh");Assert.That((bool)Get(visual,"IsShowing"),Is.True,"body replacement preserves input reversal");
            var pause=Enum.Parse(FindType("SoulShift.Core.PauseReason"),"Selection");Call(flow,"Pause",pause);yield return new WaitForSecondsRealtime(0.04f);Call(visual,"Refresh");Assert.That((bool)Get(visual,"IsShowing"),Is.True);
            PlayerInputReversal.Clear();Call(visual,"Refresh");Assert.That((bool)Get(visual,"IsShowing"),Is.False);
            Call(flow,"Resume",pause);PlayerInputReversal.TryApply(3f);Call(visual,"Refresh");((Behaviour)visual).enabled=false;
            Assert.That((bool)Get(visual,"IsShowing"),Is.False);
        }
    }

    public sealed class HunterMapAddedPresentationTests : ExecutionerPatternTestBase
    {
        private bool mainLoaded;
        private static Component FindScene(string name)=>(Component)Object.FindFirstObjectByType(FindType("SoulShift."+name),FindObjectsInactive.Include);
        private static object Call(object target,string name,params object[] args)=>target.GetType().GetMethods(Any).Single(m=>m.Name==name && m.GetParameters().Length==args.Length).Invoke(target,args);

        [UnityTest] public IEnumerator ActualMapPhasesShowRaisedScytheFlashAndFrontAndRestoreOnEnd()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity",new LoadSceneParameters(LoadSceneMode.Single));mainLoaded=true;yield return null;
            var flow=FindScene("Core.GameFlow");Call(flow,"StartGame");
            var story=FindScene("UI.Story.StoryGameplayController");if(story!=null && (bool)Get(story,"IsShowing"))Call(story,"SkipCurrentStory");
            yield return null;
            foreach(var name in new[]{"Core.SpawnDirector","Bosses.BossArrivalSequence","Player.CollapseSystem"}){var c=FindScene(name);if(c!=null)((Behaviour)c).enabled=false;}
            var source=FindScene("HunterMapChange.HunterMapChangeController");Assert.That(source,Is.Not.Null);
            source.gameObject.SetActive(true);((Behaviour)source).enabled=true;
            var actor=new GameObject("ArtHunter");spawned.Add(actor);var renderer=actor.AddComponent<SpriteRenderer>();
            var library=Resources.Load("BossAddedActionLibrary");var poses=(Sprite[])Get(library,"hunterRaise");renderer.sprite=poses[0];var original=renderer.sprite;
            var type=FindType("SoulShift.Player.HunterMapChangePresentation");var visual=source.GetComponent(type)??source.gameObject.AddComponent(type);
            Call(source,"BeginEncounter",actor);Call(source,"Advance",30f);
            Assert.That(Get(source,"Phase").ToString(),Is.EqualTo("Raise"));Call(visual,"Refresh");Assert.That((bool)Get(visual,"IsShowing"),Is.True,"phase="+Get(source,"Phase")+", source="+((Behaviour)source).isActiveAndEnabled+", visual="+((Behaviour)visual).isActiveAndEnabled+", flow="+Get(flow,"State")+", boss="+Get(source,"ActiveBoss"));
            Call(source,"Advance",0.71f);Assert.That(Get(source,"Phase").ToString(),Is.EqualTo("Flash"));Call(visual,"Refresh");
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t=>t.name=="HunterMapShiftFlash"),Is.True);
            Call(source,"Advance",0.31f);Call(visual,"Refresh");
            // #638: 확산 경계에는 포탈 외곽선(테두리·메아리 테두리·그림자 띠·포탈 링)이 없고 석판 뒤집기만 남는다.
            var radius=(float)Get(source,"SpreadFrontRadius");Assert.That(radius,Is.GreaterThan(0f),"the map spread owns the front");
            AssertNoPortalOutline();
            Call(source,"Advance",0.3f);Call(visual,"Refresh");Assert.That((float)Get(source,"SpreadFrontRadius"),Is.GreaterThan(radius));
            AssertNoPortalOutline();
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t=>t.name=="HunterMapSpread"),Is.True,"slab-flip spread keeps running");
            Assert.That(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Any(r=>r.name=="SlabGlint"),Is.True,"slab outlines stay");
            Call(source,"EndEncounter");Assert.That((bool)Get(visual,"IsShowing"),Is.False);Assert.That(renderer.sprite,Is.EqualTo(original));
        }
        private static void AssertNoPortalOutline()
        {
            var lines=Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None);
            Assert.That(lines.Select(l=>l.name).Where(n=>n=="Rim" || n=="EchoRim" || n=="PortalRim" || n=="PortalInnerShadow" || n.StartsWith("Shadow")),Is.Empty,"no portal outline lines");
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t=>t.name=="HunterMapSpreadPortal"),Is.False,"no fallback portal ring");
        }
        [UnityTearDown] public IEnumerator CleanMain()
        {
            Time.timeScale=1f;if(mainLoaded)foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())Object.Destroy(root);
            mainLoaded=false;yield return null;
        }
    }
}
#endif
