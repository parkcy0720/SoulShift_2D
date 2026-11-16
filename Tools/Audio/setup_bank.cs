// Evaluate through Unity CLI: script eval_file --file Tools/Audio/setup_bank.cs
// Creates ONLY the dedicated audio settings/prefab. No shared scene/prefab writes.
if (UnityEditor.EditorApplication.isPlaying) throw new System.InvalidOperationException("Stop Play before audio setup");
var settingsPath = "Assets/_Project/Audio/Resources/SoulSfxSettings.asset";
var audioPaths = UnityEditor.AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/_Project/Audio" });
foreach (var guid in audioPaths)
{
    var path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
    if (!path.StartsWith("Assets/_Project/Audio/Resources/SoulSfx/")
        && !path.StartsWith("Assets/_Project/Audio/UI/GameScreens/")
        && !path.StartsWith("Assets/_Project/Audio/Skills/")) continue;
    var importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.AudioImporter;
    if (importer == null) continue;
    var sample = importer.defaultSampleSettings;
    if (sample.compressionFormat == UnityEngine.AudioCompressionFormat.PCM && sample.loadType == UnityEngine.AudioClipLoadType.DecompressOnLoad) continue;
    sample.compressionFormat = UnityEngine.AudioCompressionFormat.PCM;
    sample.loadType = UnityEngine.AudioClipLoadType.DecompressOnLoad;
    sample.sampleRateSetting = UnityEditor.AudioSampleRateSetting.PreserveSampleRate;
    importer.defaultSampleSettings = sample;
    importer.SaveAndReimport();
}
var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<SoulShift.Player.SoulSfxSettings>(settingsPath);
if (settings == null)
{
    settings = UnityEngine.ScriptableObject.CreateInstance<SoulShift.Player.SoulSfxSettings>();
    UnityEditor.AssetDatabase.CreateAsset(settings, settingsPath);
}
var prefabPath = "Assets/_Project/Scripts/Player/Resources/SoulSfxRig.prefab";
if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(prefabPath) == null)
{
    var root = new UnityEngine.GameObject("Soul SFX — original soft bank");
    try
    {
        root.AddComponent<SoulShift.Player.SoulSfx>();
        root.AddComponent<SoulShift.Player.SoulSfxBindings>();
        root.AddComponent<SoulShift.Player.SoulAmbientSfx>();
        UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
    }
    finally { UnityEngine.Object.DestroyImmediate(root); }
}
UnityEditor.AssetDatabase.SaveAssets();
return new { settings = settingsPath, prefab = prefabPath, clips = UnityEngine.Resources.LoadAll<UnityEngine.AudioClip>("SoulSfx").Length };
