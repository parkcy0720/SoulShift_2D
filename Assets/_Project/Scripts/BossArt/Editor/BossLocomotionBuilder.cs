using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 보스 3종의 대기·걷기 8방향 시트(BossLocomotion_v7/Sheets)로 클립·컨트롤러를 만들고 Boss_Mid1·Mid2·Final 프리팹의
    /// Visual에 연결한다(#176). 재실행해도 기존 클립·컨트롤러를 갱신만 하고 프리팹 연결을 다시 맞춘다.
    /// Visual의 SpriteRenderer·Animator·Transform 위치/크기만 바꾸며 보스 정의·충돌체·AI는 건드리지 않는다.
    /// Death_·Corpse_ 시트는 아직 없어 만들지 않는다. EnemyAnimator2D는 없는 상태를 무시한다.
    /// </summary>
    public static class BossLocomotionBuilder
    {
        public const string SheetRoot = "Assets/_Project/Art/Characters/Generated/BossLocomotion_v7/Sheets";
        public const string OutputRoot = "Assets/_Project/Animations/Bosses";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Bosses";
        private const string VisualName = "Visual";
        private const float IdleFps = 2f;
        private const float PixelsPerUnit = 32f;
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        private sealed class Spec
        {
            public string Character;      // 시트 파일 접두어
            public string Prefab;         // 연결할 보스 프리팹
            public float WalkFps;
            public int SilhouetteHeight;  // 시트 manifest의 totalSilhouetteHeightMax(px)
            public float VisualScale;     // Visual 자식 배율. 1이면 시트 크기 그대로
        }

        // 보스 종류와 단계의 대응은 기획서에 없다. 시트 순서(집행관·감찰관·사냥꾼)대로 1차·2차·최종에 둔다. 바꾸려면 Prefab만 바꾼다.
        // 시트가 256px 칸이라 1배로 두면 중간 보스가 화면 높이의 절반, 최종 보스가 화면 밖으로 나간다. 중간 보스 0.7배, 최종 보스 0.45배로 둔다(테스트 후 조정, TBD-15).
        private static readonly Spec[] Specs =
        {
            new Spec { Character = "warden",    Prefab = "Boss_Mid1",  WalkFps = 8f,  SilhouetteHeight = 88,  VisualScale = 0.7f },
            new Spec { Character = "inspector", Prefab = "Boss_Mid2",  WalkFps = 10f, SilhouetteHeight = 96,  VisualScale = 0.7f },
            new Spec { Character = "hunter",    Prefab = "Boss_Final", WalkFps = 8f,  SilhouetteHeight = 136, VisualScale = 0.45f },
        };

        [MenuItem("Tools/SoulShift/Bosses/Build Boss Locomotion (Idle, Walk)")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");

            foreach (var spec in Specs) Build(spec);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Boss locomotion built: 3 controllers, 48 clips, 3 prefabs linked.");
        }

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Mid1 Near Player (Play Mode)")]
        private static void SpawnMid1() => SpawnNearPlayer("Boss_Mid1");

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Mid2 Near Player (Play Mode)")]
        private static void SpawnMid2() => SpawnNearPlayer("Boss_Mid2");

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Final Near Player (Play Mode)")]
        private static void SpawnFinal() => SpawnNearPlayer("Boss_Final");

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Mid1 Near Player (Play Mode)", true)]
        private static bool CanSpawnMid1() => EditorApplication.isPlaying;

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Mid2 Near Player (Play Mode)", true)]
        private static bool CanSpawnMid2() => EditorApplication.isPlaying;

        [MenuItem("Tools/SoulShift/Bosses/Spawn Boss_Final Near Player (Play Mode)", true)]
        private static bool CanSpawnFinal() => EditorApplication.isPlaying;

        /// <summary>Play 모드 확인용. 보스는 5·10·15분에 나오므로, 기다리지 않고 플레이어 오른쪽 6유닛에 불러낸다. 씬은 저장하지 않는다.</summary>
        private static void SpawnNearPlayer(string prefabName)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{prefabName}.prefab");
            if (player == null || prefab == null)
            {
                Debug.LogWarning($"Player 태그 오브젝트나 {prefabName} 프리팹을 찾지 못했습니다.");
                return;
            }

            var boss = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            boss.transform.position = player.transform.position + new Vector3(6f, 0f, 0f);
            Selection.activeGameObject = boss;
        }

        private static void Build(Spec spec)
        {
            string folder = $"{OutputRoot}/{spec.Character}";
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            var idle = LoadSprites(spec.Character, "idle");
            var walk = LoadSprites(spec.Character, "walk");

            string controllerPath = $"{folder}/Boss_{spec.Character}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;

            foreach (var dir in Directions)
            {
                var idleClip = LoadOrCreate($"{folder}/Idle_{dir}.anim");
                ConfigureClip(idleClip, Frames(idle, spec.Character, "idle", dir, 2), IdleFps);
                var walkClip = LoadOrCreate($"{folder}/Walk_{dir}.anim");
                ConfigureClip(walkClip, Frames(walk, spec.Character, "walk", dir, 8), spec.WalkFps);
                SetState(machine, "Idle_" + dir, idleClip);
                SetState(machine, "Walk_" + dir, walkClip);
            }

            machine.defaultState = machine.states.Select(s => s.state).First(s => s.name == "Idle_S");
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            LinkPrefab(spec, controller, idle[$"{spec.Character}_idle_8dir_S_0"]);
        }

        private static void LinkPrefab(Spec spec, AnimatorController controller, Sprite firstSprite)
        {
            string path = $"{PrefabFolder}/{spec.Prefab}.prefab";
            if (!File.Exists(path)) throw new FileNotFoundException(path);

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var visual = root.transform.Find(VisualName);
                if (visual == null) throw new InvalidOperationException($"{spec.Prefab}에 {VisualName} 자식이 없습니다.");

                var animator = visual.GetComponent<Animator>();
                var animatorData = new SerializedObject(animator);
                animatorData.FindProperty("m_Controller").objectReferenceValue = controller;
                animatorData.ApplyModifiedPropertiesWithoutUndo();

                // 기존 보스는 색 구분용 틴트를 곱했다. 새 아트의 색이 탁해지지 않도록 흰색으로 둔다.
                var rendererData = new SerializedObject(visual.GetComponent<SpriteRenderer>());
                rendererData.FindProperty("m_Sprite").objectReferenceValue = firstSprite;
                rendererData.FindProperty("m_Color").colorValue = Color.white;
                // 2D 렌더러는 Y축 기준으로 앞뒤를 정한다. 기본값(Center)이면 칸 전체의 중심이 기준이라 보스의 몸 한가운데보다 위가 되어
                // 보스 뒤에 있어야 할 적이 보스 위에 그려진다. 기준점을 발(Pivot)로 바꿔 발보다 위에 있는 적은 보스 뒤로 가게 한다.
                rendererData.FindProperty("m_SpriteSortPoint").intValue = (int)SpriteSortPoint.Pivot;
                rendererData.ApplyModifiedPropertiesWithoutUndo();

                // 새 시트의 기준점은 발 쪽이라(0.5, 0.133) 그대로 두면 몸이 루트 위로 솟는다. 몸 중심이 충돌체 중심에 오도록 내린다.
                visual.localScale = new Vector3(spec.VisualScale, spec.VisualScale, 1f);
                float bodyCenterY = spec.SilhouetteHeight / 2f / PixelsPerUnit * spec.VisualScale;
                visual.localPosition = new Vector3(0f, -bodyCenterY, 0f);

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static System.Collections.Generic.Dictionary<string, Sprite> LoadSprites(string character, string motion)
        {
            string path = $"{SheetRoot}/{character}_{motion}_8dir.png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
            if (sprites.Count == 0) throw new FileNotFoundException("No sprites in " + path + " (Unity에서 가져오기가 끝났는지 확인하세요)");
            return sprites;
        }

        private static Sprite[] Frames(System.Collections.Generic.Dictionary<string, Sprite> sprites, string character, string motion, string dir, int count)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string name = $"{character}_{motion}_8dir_{dir}_{i}";
                if (!sprites.TryGetValue(name, out frames[i])) throw new InvalidOperationException("스프라이트를 찾지 못했습니다: " + name);
            }

            return frames;
        }

        private static AnimationClip LoadOrCreate(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            return clip;
        }

        private static void SetState(AnimatorStateMachine machine, string name, Motion motion)
        {
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
            state.motion = motion;
        }

        private static void ConfigureClip(AnimationClip clip, Sprite[] frames, float fps)
        {
            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
        }
    }
}
