using System;
using System.IO;
using System.Linq;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Mobs;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 그림자 잡몹 A의 정의·애니메이터 컨트롤러·프리팹을 만든다(#142).
    /// 프리팹은 Enemy_Warrior의 Variant로 정의·충돌체·모양만 바꾸고 빙의 어댑터는 뺀다. 잡몹은 시체를 남기지 않고 즉시 사라진다.
    /// 수치는 기획서에 없는 임시값이며 팀 합의 전까지 Inspector에서 바꾼다. 이미 있는 정의 에셋은 덮어쓰지 않는다.
    /// </summary>
    public static class MobPrefabBuilder
    {
        public const string ArtRoot = "Assets/_Project/Art/Characters/Generated/MobShadowA_v1";
        public const string SheetPath = ArtRoot + "/mob_shadow_a_walk_8dir.png";
        public const string ControllerPath = ArtRoot + "/MobShadowA.controller";
        public const string DefinitionPath = "Assets/_Project/Data/Enemies/Enemy_MobShadowA.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab";

        private const string BasePrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private const string VisualName = "Visual";
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        // 4종 적보다 작고 약한 임시값(TBD-17). 기획서에는 수치가 없다.
        private const string Id = "enemy.mob.shadow-a";
        private const float MaxHealth = 30f;
        private const float MoveSpeed = 2f;
        private const float AttackRange = 0.8f;
        private const float AttackDamage = 3f;
        private const float AttackInterval = 1.5f;
        private static readonly Vector2 ColliderSize = new Vector2(0.5f, 0.5f);

        [MenuItem("Tools/SoulShift/Mobs/Build Shadow Mob A")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            if (!File.Exists(SheetPath)) throw new FileNotFoundException(SheetPath);

            EnsureDefinition();
            EnsureController();
            BuildPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Mob_ShadowA built: definition, controller, prefab.");
        }

        /// <summary>Play 모드 확인용. Hierarchy로 끌어다 놓으면 월드 (0, 0)에 생겨 화면 밖이므로, 플레이어 오른쪽 3유닛에 잡몹을 만든다.</summary>
        [MenuItem("Tools/SoulShift/Mobs/Spawn Shadow Mob A Near Player (Play Mode)")]
        public static void SpawnNearPlayer()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (player == null || prefab == null)
            {
                Debug.LogWarning("Player 태그 오브젝트나 Mob_ShadowA 프리팹을 찾지 못했습니다.");
                return;
            }

            var mob = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            mob.transform.position = player.transform.position + new Vector3(3f, 0f, 0f);
            Selection.activeGameObject = mob;
        }

        [MenuItem("Tools/SoulShift/Mobs/Spawn Shadow Mob A Near Player (Play Mode)", true)]
        private static bool CanSpawnNearPlayer() => EditorApplication.isPlaying;

        private static void EnsureDefinition()
        {
            if (AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefinitionPath) != null) return;

            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            var data = new SerializedObject(definition);
            data.FindProperty("id").stringValue = Id;
            data.FindProperty("displayName").stringValue = "Shadow Mob A";
            data.FindProperty("maxHealth").floatValue = MaxHealth;
            data.FindProperty("moveSpeed").floatValue = MoveSpeed;
            data.FindProperty("detectionRange").floatValue = 6f;
            data.FindProperty("alwaysChase").boolValue = true;
            data.FindProperty("attackRange").floatValue = AttackRange;
            data.FindProperty("attackDamage").floatValue = AttackDamage;
            data.FindProperty("attackInterval").floatValue = AttackInterval;
            data.FindProperty("leavesPossessableCorpse").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
        }

        /// <summary>EnemyAnimator2D가 부르는 Idle_·Walk_ 상태를 방향별로 만든다. 잡몹은 걷기 클립 하나를 둘 다에 쓴다. Death_·Corpse_ 상태는 없다(시체 없음).</summary>
        private static void EnsureController()
        {
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            AnimatorState defaultState = null;
            foreach (var direction in Directions)
            {
                var clipPath = $"{ArtRoot}/Animations/MobShadowA_Walk_{direction}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (clip == null) throw new FileNotFoundException(clipPath);

                var walk = machine.AddState("Walk_" + direction);
                walk.motion = clip;
                var idle = machine.AddState("Idle_" + direction);
                idle.motion = clip;
                if (direction == "S") defaultState = idle;
            }

            machine.defaultState = defaultState;
            EditorUtility.SetDirty(controller);
        }

        private static void BuildPrefab()
        {
            if (!File.Exists(PrefabPath))
            {
                var baseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath);
                if (baseAsset == null) throw new FileNotFoundException(BasePrefabPath);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(baseAsset);
                try
                {
                    instance.name = "Mob_ShadowA";
                    PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                root.name = "Mob_ShadowA";
                SetReference(root.GetComponent<EnemyLifecycle2D>(), "definition",
                    AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefinitionPath));

                // 잡몹은 빙의할 수 없고(FR-O07) 시체를 남기지 않으므로 빙의 어댑터를 뺀다.
                var possession = root.GetComponent<EnemyPossessableCorpseAdapter>();
                if (possession != null) UnityEngine.Object.DestroyImmediate(possession);

                if (root.GetComponent<MobDropOnDeath>() == null) root.AddComponent<MobDropOnDeath>();

                var collider = root.GetComponent<BoxCollider2D>();
                var colliderData = new SerializedObject(collider);
                colliderData.FindProperty("m_Size").vector2Value = ColliderSize;
                colliderData.ApplyModifiedPropertiesWithoutUndo();

                var visual = root.transform.Find(VisualName);
                SetReference(visual.GetComponent<Animator>(), "m_Controller",
                    AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath));
                var rendererData = new SerializedObject(visual.GetComponent<SpriteRenderer>());
                rendererData.FindProperty("m_Sprite").objectReferenceValue = FirstSprite();
                rendererData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetReference(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            if (target == null) throw new InvalidOperationException("Missing component for " + property);
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Sprite FirstSprite()
        {
            return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
                .First(s => s.name == "mob_shadow_a_walk_8dir_0");
        }
    }
}
