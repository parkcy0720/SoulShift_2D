using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;

namespace SoulShift.Player
{
    /// <summary>입력 반전과 아직 병합 전인 #574 도약의 공개 표시 정보만 읽는 A 연출 어댑터.</summary>
    public sealed class BossAddedPatternPresentation : MonoBehaviour
    {
        private BossPatternController host;
        private BossInputReversalPattern reversal;
        private EnemyHealth health;
        private BossAddedActionLibrary library;
        private bool awaitingReversal, awaitingWarning;
        private BossActionSprite warning, pulse, arrows;
        private float pulseAge;
        private float pulseRadius;
        private readonly List<BossActionSprite> oneShots=new List<BossActionSprite>();
        // #574 has not merged. Keep its optional public presentation contract late-bound,
        // so this PR compiles on develop without copying B's pattern or enum.
        private MonoBehaviour leap;
        private PropertyInfo leapCount, landCount, landingPosition, landingRadius, leapStep;
        private Transform liftedBody;
        private Vector3 originalBodyPosition;
        private Vector2 flightStart;
        private BossActionSprite shadow;
        private int observedLeaps, observedLandings;
        public int LandingVfxCount { get; private set; }
        public int ReversalVfxCount { get; private set; }
        public bool HasReversalWarning => warning!=null;

        private void OnEnable()
        {
            library=BossAddedActionLibrary.Load();
            host=GetComponent<BossPatternController>();
            reversal=GetComponent<BossInputReversalPattern>();
            health=GetComponent<EnemyHealth>();
            if(host!=null){host.PatternStarted+=Started;host.PatternActivated+=Activated;}
            foreach(var component in GetComponents<MonoBehaviour>())
            {
                if(component==null || component.GetType().Name!="BossLeapLandingPattern")continue;
                var type=component.GetType();
                leapStep=type.GetProperty("Step");
                leapCount=type.GetProperty("LeapCount");landCount=type.GetProperty("LandCount");
                landingPosition=type.GetProperty("LandingPosition");landingRadius=type.GetProperty("LandingRadius");
                if(leapCount!=null && landCount!=null && landingPosition!=null && landingRadius!=null)leap=component;
                break;
            }
        }
        private void Started(BossPatternKind kind)
        {
            awaitingWarning=kind==BossPatternKind.InputReversal;
            awaitingReversal=false;
        }
        private void Activated(BossPatternKind kind)
        {
            if((int)kind==205) // #574 public enum contract; body-only lift never moves physics root
            {
                observedLeaps=observedLandings=0;flightStart=transform.position;
                var body=BossActionSprite.BodyOf(gameObject);
                if(body!=null && body.transform!=transform){liftedBody=body.transform;originalBodyPosition=liftedBody.localPosition;}
                return;
            }
            if(kind!=BossPatternKind.InputReversal)return;
            awaitingWarning=false;awaitingReversal=true;
            Close(ref warning);
        }
        private void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(library==null)return;
            if(host==null || !host.isActiveAndEnabled){Clear();return;}
            var flow=GameFlow.Instance;
            if((health!=null && !health.IsAlive) || (flow!=null && flow.State!=GameState.Play && flow.State!=GameState.Pause)) { Clear();return; }
            if(flow!=null && flow.State==GameState.Pause)return;
            if(reversal!=null && reversal.isActiveAndEnabled)
            {
                if(awaitingWarning && host.Phase==BossPatternPhase.Telegraph && !reversal.WasSkippedByReuseLimit)
                {
                    awaitingWarning=false;
                    warning=BossActionSprite.Create("InputReversalWarningSymbol",new[]{library.reversalMark},reversal.Center,0.8f,gameObject,-2,false);
                }
                if(warning!=null && host.Phase!=BossPatternPhase.Telegraph)Close(ref warning);
                if(awaitingReversal && reversal.ImpactCount>0 && !reversal.WasSkippedByReuseLimit)
                {
                    awaitingReversal=false;EmitReversal(reversal.Center,reversal.Radius);
                }
            }
            if(leap!=null && leap.isActiveAndEnabled)
            {
                UpdateFlight();
                var count=(int)leapCount.GetValue(leap);
                if(count!=observedLeaps)
                {
                    observedLeaps=count;
                    var dust=BossActionSprite.Create("BossLeapTakeoffDust",BossFeelFxSprites.Load(BossFeelFxSprites.EntranceDust),transform.position,2.5f,gameObject,-2,true,16f);
                    if(dust!=null)oneShots.Add(dust);
                }
                count=(int)landCount.GetValue(leap);
                if(count!=observedLandings)
                {
                    observedLandings=count;
                    var center=(Vector2)landingPosition.GetValue(leap);var radius=(float)landingRadius.GetValue(leap);
                    var impact=BossActionSprite.Create("BossLeapLandingImpact",library.leapImpact,center,radius*2f,gameObject,1,true,library.impactFps);
                    if(impact!=null){oneShots.Add(impact);LandingVfxCount++;}
                    SoulSfx.Play("boss.action.leap_land",library.impactGain);
                }
            }
            oneShots.RemoveAll(fx=>fx==null);
        }
        private void UpdateFlight()
        {
            var inAir=leapStep!=null && leapStep.GetValue(leap).ToString()=="Air";
            if(!inAir){RestoreFlight();return;}
            var target=(Vector2)landingPosition.GetValue(leap);var path=target-flightStart;
            var progress=path.sqrMagnitude>0.0001f?Mathf.Clamp01(Vector2.Dot((Vector2)transform.position-flightStart,path)/path.sqrMagnitude):0.5f;
            if(liftedBody!=null)liftedBody.localPosition=originalBodyPosition+Vector3.up*(Mathf.Sin(progress*Mathf.PI)*library.leapLiftHeight);
            if(shadow==null && library.leapShadow!=null)
                shadow=BossActionSprite.Create("BossLeapGroundShadow",new[]{library.leapShadow},transform.position,1.8f,gameObject,-4,false);
            if(shadow!=null){shadow.transform.position=transform.position;shadow.Display.color=new Color(1,1,1,0.65f);}
        }
        private void RestoreFlight()
        {
            if(liftedBody!=null)liftedBody.localPosition=originalBodyPosition;
            Close(ref shadow);liftedBody=null;
        }
        private void EmitReversal(Vector2 center,float radius)
        {
            Close(ref pulse);Close(ref arrows);
            pulseRadius=radius;pulseAge=0f;
            pulse=BossActionSprite.Create("InputReversalWave",new[]{library.mapFront},center,0.1f,gameObject,1,false);
            arrows=BossActionSprite.Create("InputReversalBurst",new[]{library.reversalMark},center,1.2f,gameObject,2,false);
            if(pulse!=null)pulse.Display.color=new Color(0.9f,0.25f,1f);
            ReversalVfxCount++;SoulSfx.Play("boss.action.input_reversal",library.impactGain);
        }
        private void Update()
        {
            if(pulse==null || Time.timeScale<=0f)return;
            pulseAge+=Time.deltaTime;var t=Mathf.Clamp01(pulseAge/0.3f);
            pulse.SetDiameter(Mathf.Lerp(0.1f,pulseRadius*2f,t));pulse.Display.color=new Color(0.9f,0.25f,1f,1f-t);
            if(arrows!=null){arrows.transform.rotation=Quaternion.Euler(0,0,t*180f);arrows.Display.color=new Color(1,1,1,1f-t);}
            if(t>=1f){Close(ref pulse);Close(ref arrows);}
        }
        private static void Close(ref BossActionSprite fx){if(fx!=null)fx.Close();fx=null;}
        private void Clear()
        {
            awaitingWarning=awaitingReversal=false;RestoreFlight();liftedBody=null;
            Close(ref warning);Close(ref pulse);Close(ref arrows);
            foreach(var fx in oneShots)if(fx!=null)fx.Close();oneShots.Clear();
            SoulSfx.StopMatching(id=>id=="boss.action.leap_land" || id=="boss.action.input_reversal");
        }
        private void OnDisable()
        {
            if(host!=null){host.PatternStarted-=Started;host.PatternActivated-=Activated;}
            Clear();
        }
    }
}
