using UnityEngine;
using SoulShift.Combat;
using SoulShift.Core;

namespace SoulShift.Player
{
    /// <summary>영혼도 받는 입력 반전만 표시한다. 다른 상태 표시 작업과 프리팹을 건드리지 않는다.</summary>
    public sealed class InputReversalPresentation : MonoBehaviour
    {
        private BossActionSprite marker;
        public bool IsShowing => marker != null && marker.gameObject.activeSelf;
        private void LateUpdate() => Refresh();
        public void Refresh()
        {
            var flow=GameFlow.Instance;
            if(!PlayerInputReversal.IsActive || (flow!=null && flow.State!=GameState.Play && flow.State!=GameState.Pause)) { Clear(); return; }
            var library=BossAddedActionLibrary.Load();
            if(library==null || library.reversalMark==null) return;
            if(marker==null) marker=BossActionSprite.Create("InputReversalStatus",new[]{library.reversalMark},transform.position,
                library.markerSize,gameObject,20,false);
            if(marker!=null)
            {
                marker.transform.position=transform.position+Vector3.up*library.markerHeight;
                marker.transform.rotation=Quaternion.Euler(0,0,Time.time*40f);
            }
        }
        private void Clear(){if(marker!=null)marker.Close();marker=null;}
        private void OnDisable()=>Clear();
        private void OnDestroy()=>Clear();
    }
}
