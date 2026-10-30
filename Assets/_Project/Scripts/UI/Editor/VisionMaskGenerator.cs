using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 붕괴 시야 마스크 머티리얼과 VisionMask.prefab을 만든다.
    /// Prefab은 Canvas 아래에 전체 화면으로 놓는 이미지다. GameFlow·플레이어·카메라는 Scene 오브젝트라
    /// Prefab에는 비워 두고 배치한 Scene에서 연결한다(메인 Scene은 MainSceneBuilder가 연결한다).
    /// 다시 실행하면 같은 경로의 결과물을 덮어쓴다.
    /// </summary>
    public static class VisionMaskGenerator
    {
        private const string ShaderName = "SoulShift/UI/VisionMask";
        private const string MaterialPath = "Assets/_Project/Art/UI/VisionMask.mat";
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/VisionMask.prefab";

        [MenuItem("Tools/SoulShift/UI/Create Vision Mask Prefab", priority = 12)]
        public static void CreateVisionMaskPrefab()
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogError($"[VisionMask] 셰이더를 찾지 못했습니다: {ShaderName}");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            // 기본 암전 색은 검정. 값(중심·반경·암전)은 CollapseVisionMask가 Play 중 복사본에만 넣는다.
            material.SetColor("_Color", Color.black);
            EditorUtility.SetDirty(material);

            var root = new GameObject("VisionMask", typeof(RectTransform));
            try
            {
                Stretch((RectTransform)root.transform);
                var image = root.AddComponent<Image>();
                image.material = material;
                image.color = Color.white;
                image.raycastTarget = false; // 마스크가 버튼 클릭을 막지 않게 한다.

                var mask = root.AddComponent<CollapseVisionMask>();
                SetSerialized(mask, "maskImage", image);

                EnsureFolder("Assets/_Project/Prefabs/UI");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[VisionMask] {PrefabPath} 생성");
        }
    }
}
