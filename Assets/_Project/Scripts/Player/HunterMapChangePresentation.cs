using UnityEngine;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.HunterMapChange;
using SoulShift.Integration;
using SoulShift.MapEffects;

namespace SoulShift.Player
{
    /// <summary>이미 있는 맵 단계/시간을 읽어 낫 자세·섬광·확산 전선을 표시한다. 맵 타일/효과 활성 시점은 D 소유다.</summary>
    public sealed class HunterMapChangePresentation : MonoBehaviour
    {
        private HunterMapChangeController source;
        private BossAddedActionLibrary library;
        private BossActionSprite flash, front;
        private SpriteRenderer pose;
        private Sprite previousSprite;
        private EnemyHealth health;
        private int row;
        private float maxRadius;
        public bool IsShowing => flash!=null || front!=null || pose!=null;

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
                maxRadius=CameraRadius(boss.transform.position);
            }
            switch(phase)
            {
                case HunterMapChangePhase.Raise:
                    SoulSfx.Play("boss.action.map_raise",library.transitionGain,true);break;
                case HunterMapChangePhase.Flash:
                    flash=BossActionSprite.Create("HunterMapShiftFlash",library.mapFlash,boss.transform.position,6f,boss,8,false,20f);
                    SoulSfx.Play("boss.action.map_flash",library.transitionGain,true);break;
                case HunterMapChangePhase.Spread:
                    Close(ref flash);
                    front=BossActionSprite.Create("HunterMapSpreadFront",new[]{library.mapFront},boss.transform.position,0.1f,boss,-3,false);
                    SoulSfx.Play("boss.action.map_spread",library.transitionGain,true);break;
            }
            Refresh();
        }
        private static float CameraRadius(Vector2 center)
        {
            var camera=Camera.main;if(camera==null)return 24f;
            var radius=1f;
            for(var x=0;x<2;x++)for(var y=0;y<2;y++)
            {
                var corner=(Vector2)camera.ViewportToWorldPoint(new Vector3(x,y,-camera.transform.position.z));
                radius=Mathf.Max(radius,Vector2.Distance(center,corner)+2f);
            }
            return radius;
        }
        private Color Tint(MapEffectMap map)
        {
            switch(map)
            {
                case MapEffectMap.Lava:return library.lava;
                case MapEffectMap.Platform:return library.platform;
                case MapEffectMap.FearGraveyard:return library.graveyard;
                default:return library.ruins;
            }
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
                foreach(PauseReason reason in System.Enum.GetValues(typeof(PauseReason)))
                    if(reason!=PauseReason.MapChange && flow.IsPausedFor(reason))
                    {StopSounds();return;}
            }
            var elapsed=source.TransitionElapsed;
            if(pose!=null && library.hunterRaise!=null && library.hunterRaise.Length==24)
            {
                var frame=Mathf.Clamp(Mathf.FloorToInt(elapsed/HunterMapChangeRules.RaiseSeconds*3f),0,2);
                pose.sprite=library.hunterRaise[row*3+frame];
            }
            if(flash!=null)flash.Sample(Mathf.Max(0f,elapsed-HunterMapChangeRules.RaiseSeconds));
            if(front!=null)
            {
                var progress=HunterMapChangeRules.SpreadProgress(elapsed);
                front.SetDiameter(Mathf.Max(0.1f,progress*maxRadius*2f));
                var color=Tint(source.TargetMap);color.a=1f-Mathf.InverseLerp(0.75f,1f,progress);front.Display.color=color;
            }
        }
        private static void Close(ref BossActionSprite fx){if(fx!=null)fx.Close();fx=null;}
        private static void StopSounds()=>SoulSfx.StopMatching(id=>id!=null && id.StartsWith("boss.action.map_",System.StringComparison.Ordinal));
        private void Clear()
        {
            Close(ref flash);Close(ref front);
            if(pose!=null && (health==null || health.IsAlive))pose.sprite=previousSprite;
            pose=null;previousSprite=null;StopSounds();
        }
        private void OnDisable(){if(source!=null)source.PhaseChanged-=PhaseChanged;Clear();}
    }
}
