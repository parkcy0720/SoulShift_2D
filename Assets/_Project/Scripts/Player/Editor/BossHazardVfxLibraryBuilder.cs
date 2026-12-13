using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Player.Editor
{
    public static class BossHazardVfxLibraryBuilder
    {
        private const string Folder = "Assets/_Project/Art/BossSkillVfx/EnvironmentHazards_v1";
        [MenuItem("SOUL SHIFT/Art/Build Boss Hazard VFX Library")]
        public static void Build()
        {
            var resourceFolder = Folder + "/Resources";
            if (!AssetDatabase.IsValidFolder(resourceFolder)) AssetDatabase.CreateFolder(Folder, "Resources");
            var path = resourceFolder + "/BossHazardVfxLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<BossHazardVfxLibrary>(path);
            if (library == null) { library = ScriptableObject.CreateInstance<BossHazardVfxLibrary>(); AssetDatabase.CreateAsset(library, path); }
            library.furnace = Frames("FurnaceFlame_v1");
            library.beam = Frames("WatchBeamTile_v1");
            library.beamLeft = Frames("WatchBeamCapLeft_v1").Single();
            library.beamRight = Frames("WatchBeamCapRight_v1").Single();
            library.rift = Frames("SoulRift_v1");
            if (library.furnace.Length != 8 || library.beam.Length != 6 || library.rift.Length != 6)
                throw new InvalidDataException("환경 공격 프레임 수가 기존 계약과 다릅니다.");
            EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            Debug.Log("Boss hazard VFX library built without editing PNG import settings, Scene or Prefab.");
        }
        private static Sprite[] Frames(string name) => AssetDatabase.LoadAllAssetsAtPath(Folder + "/" + name + ".png").OfType<Sprite>().OrderBy(s => s.name, System.StringComparer.Ordinal).ToArray();
    }
}
