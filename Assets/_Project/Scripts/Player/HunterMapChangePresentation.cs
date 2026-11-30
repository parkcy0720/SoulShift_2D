using UnityEngine;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.HunterMapChange;
using SoulShift.Integration;
using SoulShift.MapEffects;

namespace SoulShift.Player
{
    /// <summary>이미 있는 맵 단계/시간을 읽어 낫 자세·섬광을 표시한다. 확산 경계는 포탈 외곽선 없이 석판 뒤집기(HunterMapSpread)만 보인다(#638). 맵 타일/효과 활성 시점은 D 소유다.</summary>
    public sealed class HunterMapChangePresentation : MonoBehaviour
    {
        private HunterMapChangeController source;
        private BossAddedActionLibrary library;
        private BossActionSprite flash, portalSeed;
        private Vector2 portalCenter;
        private SpriteRenderer pose;
        private Sprite previousSprite;
        private EnemyHealth health;
        private int row;
        private bool soundsStarted;
        public bool IsShowing => flash!=null || pose!=null;

        private void OnEnable()
        {
            source=GetComponent<HunterMapChangeController>();library=BossAddedActionLibrary.Load();
            if(source!=null){source.PhaseChanged+=PhaseChanged;if(source.IsTransitioning)PhaseChanged(source.Phase,source.TargetMap);}
        }
        private void PhaseChanged(HunterMapChangePhase phase,MapEffectMap map)
        {
            if(library==null || source==null)return;
            if(phase==HunterMapChangePhase.None){Clear();return;}
            var boss=source.ActiveBoss;if(boss==null)return;
            if(pose==null)
            {
                pose=BossActionSprite.BodyOf(boss);
                previousSprite=pose!=null?pose.sprite:null;health=boss.GetComponent<EnemyHealth>();
                var pattern=boss.GetComponent<BossPatternController>();
                var direction=pattern!=null && pattern.TargetPlayer!=null?(Vector2)(pattern.TargetPlayer.transform.position-boss.transform.position):Vector2.down;
                row=EnemyAnimator2D.DirectionFromVector(direction);
                portalCenter=boss.transform.position;
            }
            switch(phase)
            {
                case HunterMapChangePhase.Raise:
                    portalSeed=BossActionSprite.Create("HunterMapPortalSeed",library.hunterPortal,portalCenter,5f,boss,-3,false,12f);
                    soundsStarted=true;SoulSfx.Play("boss.action.map_raise",library.transitionGain,true);break;
                case HunterMapChangePhase.Flash:
                    flash=BossActionSprite.Create("HunterMapShiftFlash",library.mapFlash,boss.transform.position,6f,boss,8,false,20f);
                    soundsStarted=true;SoulSfx.Play("boss.action.map_flash",library.transitionGain,true);break;
                case HunterMapChangePhase.Spread:
                    // 확산 경계는 HunterMapSpread의 석판 뒤집기만 보인다. 포탈 외곽선은 그리지 않는다(#638).
                    Close(ref flash);Close(ref portalSeed);
                    soundsStarted=true;SoulSfx.Play("boss.action.map_spread",library.transitionGain,true);break;
            }
            Refresh();
        }
        private void LateUpdate()=>Refresh();
        public void Refresh()
        {
            if(source==null || library==null || !source.isActiveAndEnabled || !source.IsTransitioning || source.ActiveBoss==null
                || (health!=null && !health.IsAlive)){Clear();return;}
            var flow=GameFlow.Instance;
            if(flow!=null)
            {
                if(flow.State!=GameState.Play && flow.State!=GameState.Pause){Clear();return;}
                // 다른 정지 사유(설정·선택 등) 중에는 소리만 멈춘다. 시간이 멈춘 상태에서도 Animator가 덮어쓴 낫 자세를 다시 써야 해서 화면 갱신은 계속한다.
                foreach(PauseReason reason in System.Enum.GetValues(typeof(PauseReason)))
                    if(reason!=PauseReason.MapChange && flow.IsPausedFor(reason))
                    {StopSounds();break;}
            }
            var elapsed=source.TransitionElapsed;
            if(pose!=null && library.hunterRaise!=null && library.hunterRaise.Length==24)
            {
                var frame=Mathf.Clamp(Mathf.FloorToInt(elapsed/HunterMapChangeRules.RaiseSeconds*3f),0,2);
                pose.sprite=library.hunterRaise[row*3+frame];
            }
            if(portalSeed!=null)portalSeed.Sample(Mathf.Min(elapsed,0.58f));
            if(flash!=null)flash.Sample(Mathf.Max(0f,elapsed-HunterMapChangeRules.RaiseSeconds));
        }
        private static void Close(ref BossActionSprite fx){if(fx!=null)fx.Close();fx=null;}
        private static void StopSounds()=>SoulSfx.StopMatching(id=>id!=null && id.StartsWith("boss.action.map_",System.StringComparison.Ordinal));
        private void Clear()
        {
            if(flash==null && portalSeed==null && pose==null && !soundsStarted)return; // 전환 중이 아닐 때 매 프레임 정리하지 않는다
            Close(ref flash);Close(ref portalSeed);
            if(pose!=null && (health==null || health.IsAlive))pose.sprite=previousSprite;
            pose=null;previousSprite=null;StopSounds();soundsStarted=false;
        }
        private void OnDisable(){if(source!=null)source.PhaseChanged-=PhaseChanged;Clear();}
    }
}
