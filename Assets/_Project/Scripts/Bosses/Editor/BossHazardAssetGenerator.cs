using UnityEditor;
using UnityEngine;

namespace SoulShift.Bosses.EditorTools
{
    /// <summary>보스별 환경 공격 설정 에셋 3개를 임시안(제안, 팀 합의 대기, AD-Q04) 값으로 만든다. 이미 있으면 건너뛴다.</summary>
    public static class BossHazardAssetGenerator
    {
        private const string Folder = "Assets/_Project/Data/Bosses";
        private static readonly string[] Names = { "BossHazard_Mid1", "BossHazard_Mid2", "BossHazard_Final" };

        [MenuItem("Tools/SoulShift/Bosses/Create Boss Hazard Settings (TBD values)")]
        public static void CreateAssets()
        {
            for (int index = 0; index < Names.Length; index++)
            {
                var path = $"{Folder}/{Names[index]}.asset";
                if (AssetDatabase.LoadAssetAtPath<BossHazardSettings>(path) != null)
                {
                    continue;
                }

                var asset = ScriptableObject.CreateInstance<BossHazardSettings>();
                asset.ConfigureProposal(index);
                AssetDatabase.CreateAsset(asset, path);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
