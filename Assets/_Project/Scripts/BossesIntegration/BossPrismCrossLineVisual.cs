using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 교차 광선 한 줄의 그림(#504). LineRenderer가 두 점 사이를 그린다: 발사 광선은 본체 타일을 길이에 맞춰 반복하고(Tile),
    /// 예고선은 그림 한 장을 선 길이만큼 늘린다(Stretch). 판정·위치 계산은 모르고 표시만 한다(BossChainVisual과 같은 방식).
    /// 예고 오브젝트의 자식으로 붙어 호스트가 예고를 지울 때 함께 사라지고, 만든 머티리얼은 OnDestroy에서 지운다.
    /// </summary>
    internal sealed class BossPrismCrossLineVisual : MonoBehaviour
    {
        public const string ObjectName = "PrismCrossLine";

        private LineRenderer line;
        private Material material;
        private Texture2D texture;
        private bool tiled;

        /// <summary>그림이 있어 이 컴포넌트가 선을 그리는가.</summary>
        public bool IsDrawing => line != null && line.enabled;

        /// <summary>parent 아래에 선 그림을 만든다. 그림을 못 찾으면 null(호출한 쪽이 기존 표시를 그대로 둔다).</summary>
        public static BossPrismCrossLineVisual Create(Transform parent, bool beam, int sortingLayerId, int sortingOrder)
        {
            var texture = beam ? BossPrismCrossArt.LoadBeamTexture() : BossPrismCrossArt.LoadWarningTexture();
            var shader = Shader.Find("Sprites/Default");
            if (texture == null || shader == null)
            {
                return null;
            }

            var go = new GameObject(ObjectName);
            go.transform.SetParent(parent, false);
            var visual = go.AddComponent<BossPrismCrossLineVisual>();
            visual.texture = texture;
            visual.tiled = beam;
            visual.material = new Material(shader) { name = "PrismCrossLineMaterial", mainTexture = texture };

            var line = go.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 0;
            line.textureMode = beam ? LineTextureMode.Tile : LineTextureMode.Stretch;
            line.sharedMaterial = visual.material;
            line.sortingLayerID = sortingLayerId;
            line.sortingOrder = sortingOrder;
            visual.line = line;
            return visual;
        }

        /// <summary>
        /// start~end를 width(유닛) 굵기로 그린다. 부모 예고 오브젝트가 비균등 스케일로 늘어나 있어도 굵기가 변하지 않도록
        /// 이 자식에 역스케일을 준다(부모 스케일 × 역스케일 = 1).
        /// </summary>
        public void SetGeometry(Vector2 start, Vector2 end, float width)
        {
            if (line == null)
            {
                return;
            }

            var parentScale = transform.parent != null ? transform.parent.localScale : Vector3.one;
            transform.localScale = new Vector3(
                Mathf.Abs(parentScale.x) > 0.0001f ? 1f / parentScale.x : 1f,
                Mathf.Abs(parentScale.y) > 0.0001f ? 1f / parentScale.y : 1f,
                1f);

            line.SetPosition(0, new Vector3(start.x, start.y, transform.position.z));
            line.SetPosition(1, new Vector3(end.x, end.y, transform.position.z));
            width = Mathf.Max(0.01f, width);
            line.startWidth = line.endWidth = width;

            if (tiled && material != null && texture != null)
            {
                // Tile 모드는 월드 길이 1유닛에 그림 한 장이다. 한 장의 길이를 굵기 x 가로세로 비율로 잡아 고리가 늘어나거나 찌그러지지 않게 한다.
                float tileLength = width * texture.width / Mathf.Max(1, texture.height);
                material.mainTextureScale = new Vector2(1f / Mathf.Max(0.01f, tileLength), 1f);
            }
        }

        public void SetAlpha(float alpha)
        {
            if (line == null)
            {
                return;
            }

            var color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            line.startColor = line.endColor = color;
        }

        private void OnDestroy()
        {
            if (material == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(material);
            }
            else
            {
                DestroyImmediate(material);
            }
        }
    }
}
