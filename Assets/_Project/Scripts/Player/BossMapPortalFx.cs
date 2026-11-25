using UnityEngine;
using SoulShift.Core;

namespace SoulShift.Player
{
    /// <summary>기존 등장 필드의 포탈 질감을 재사용하는 표시 전용 테두리. 맵·판정·전환 시간은 바꾸지 않는다.</summary>
    public sealed class BossMapPortalFx : MonoBehaviour
    {
        private const int Segments=160;
        private LineRenderer rim, shadow;
        private BossAddedActionLibrary library;
        private Vector2 center;
        private Material shadowMaterial;
        public float Radius { get; private set; }
        public float RimWidth => rim!=null?rim.startWidth:0f;
        public static BossMapPortalFx Create(GameObject owner,BossAddedActionLibrary library,Vector2 center)
        {
            if(owner==null || library==null || library.portalRimMaterial==null)return null;
            var go=new GameObject("HunterMapSpreadPortal");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,owner.scene);
            var fx=go.AddComponent<BossMapPortalFx>();fx.library=library;fx.center=center;
            var body=BossActionSprite.BodyOf(owner);
            var layer=body!=null?body.sortingLayerID:0;var order=body!=null?body.sortingOrder-3:0;
            var shader=Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if(shader==null)shader=Shader.Find("Sprites/Default");
            if(shader!=null)
            {
                fx.shadowMaterial=new Material(shader){hideFlags=HideFlags.DontSave};
                fx.shadow=fx.Line("PortalInnerShadow",fx.shadowMaterial,layer,order-1);
            }
            fx.rim=fx.Line("PortalRim",library.portalRimMaterial,layer,order);
            fx.rim.textureMode=LineTextureMode.Tile;
            var texture=library.portalRimMaterial.mainTexture;
            if(texture!=null)fx.rim.textureScale=new Vector2(texture.height/(float)Mathf.Max(1,texture.width),1f);
            fx.Sample(library.portalStartRadius,1f);return fx;
        }
        private LineRenderer Line(string name,Material material,int layer,int order)
        {
            var go=new GameObject(name);go.transform.SetParent(transform,false);
            var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;
            line.useWorldSpace=true;line.loop=true;line.positionCount=Segments;
            line.sortingLayerID=layer;line.sortingOrder=order;line.numCapVertices=0;line.numCornerVertices=0;
            return line;
        }
        public void Sample(float radius,float opacity)
        {
            Radius=Mathf.Max(0.01f,radius);
            // World-space width and tiled pixels stay constant as the portal grows.
            rim.startWidth=rim.endWidth=library.portalRimWidth;
            var color=library.portalColor;color.a*=opacity;rim.startColor=rim.endColor=color;
            var shadowWidth=library.portalRimWidth*2f;
            if(shadow!=null)
            {
                shadow.startWidth=shadow.endWidth=shadowWidth;
                shadow.startColor=shadow.endColor=new Color(0.04f,0.01f,0.07f,0.75f*opacity);
            }
            var amplitude=BossMapThemePolicy.JaggednessAt(Radius,library.portalJaggedness,6f);
            for(var i=0;i<Segments;i++)
            {
                var angle=i*Mathf.PI*2f/Segments;var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                var r=Mathf.Max(0.01f,Radius+BossMapThemePolicy.EdgeOffset(angle,552,amplitude));
                rim.SetPosition(i,Pixel(center+direction*r));
                if(shadow!=null)shadow.SetPosition(i,Pixel(center+direction*Mathf.Max(0.01f,r-shadowWidth*0.5f)));
            }
        }
        private static Vector3 Pixel(Vector2 p)=>new Vector3(Mathf.Round(p.x*32f)/32f,Mathf.Round(p.y*32f)/32f,0f);
        public void Close(){gameObject.SetActive(false);if(Application.isPlaying)Destroy(gameObject);else DestroyImmediate(gameObject);}
        private void OnDestroy(){if(shadowMaterial!=null)Destroy(shadowMaterial);}
    }
}
