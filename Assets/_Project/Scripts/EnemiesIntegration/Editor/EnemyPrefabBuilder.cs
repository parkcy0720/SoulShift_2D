using System;
using System.IO;
using System.Linq;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>
    /// 적 4종 EnemyDefinition과 프리팹을 만든다. Enemy_Warrior는 기사 외형으로 갱신하고(파일명·GUID 유지),
    /// 나머지 3종은 Enemy_Warrior의 Prefab Variant로 정의·Body 연결·충돌체·controller만 override한다.
    /// 수치는 Body_*.asset 기본값을 옮긴 임시값(TBD)이며, 이미 있는 정의 에셋은 덮어쓰지 않는다.
    /// </summary>
    public static class EnemyPrefabBuilder
    {
        private const string DataRoot = "Assets/_Project/Data/Enemies";
        private const string PrefabRoot = "Assets/_Project/Prefabs/Enemies";
        private const string VisualName = "Visual";

        private sealed class Spec
        {
            public string Kind, Prefab, Definition, Body, Id, DisplayName;
            public Vector2 ColliderSize;
            public float VisualScale = 1f;
            public bool Ranged;
        }

        // 기사는 기존 Enemy_Warrior 수치와 충돌체를 유지한다.
        private static readonly Spec[] Variants =
        {
            new Spec { Kind = "golem", Prefab = "Enemy_Golem", Definition = "Enemy_Golem", Body = "Body_Golem",
                Id = "enemy.golem", DisplayName = "Golem", ColliderSize = new Vector2(1.2f, 1.2f) },
            new Spec { Kind = "assassin", Prefab = "Enemy_Assassin", Definition = "Enemy_Assassin", Body = "Body_Assassin",
                Id = "enemy.assassin", DisplayName = "Assassin", ColliderSize = new Vector2(0.75f, 0.75f), VisualScale = 0.85f },
            new Spec { Kind = "mage", Prefab = "Enemy_Mage", Definition = "Enemy_Mage", Body = "Body_Mage",
                Id = "enemy.mage", DisplayName = "Mage", ColliderSize = new Vector2(0.8f, 0.8f), Ranged = true },
        };

        [MenuItem("Tools/SoulShift/Enemies/Build Enemy Prefabs")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode first.");
            foreach (var spec in Variants) EnsureDefinition(spec);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            UpdateWarrior();
            foreach (var spec in Variants) BuildVariant(spec);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Enemy prefabs built: Enemy_Warrior updated, 3 variants, 3 definitions.");
        }

        private static void EnsureDefinition(Spec spec)
        {
            string path = $"{DataRoot}/{spec.Definition}.asset";
            if (AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path) != null) return;

            var body = LoadBody(spec);
            var bodyData = new SerializedObject(body);
            float attackSpeed = bodyData.FindProperty("attackSpeed").floatValue;
            float intervalBase = bodyData.FindProperty("attackIntervalBase").floatValue;

            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            var data = new SerializedObject(definition);
            data.FindProperty("id").stringValue = spec.Id;
            data.FindProperty("displayName").stringValue = spec.DisplayName;
            data.FindProperty("maxHealth").floatValue = bodyData.FindProperty("maxHp").floatValue;
            data.FindProperty("moveSpeed").floatValue = bodyData.FindProperty("moveSpeed").floatValue;
            data.FindProperty("detectionRange").floatValue = 6f;
            data.FindProperty("alwaysChase").boolValue = true;
            data.FindProperty("attackRange").floatValue = bodyData.FindProperty("attackRange").floatValue;
            data.FindProperty("attackDamage").floatValue = bodyData.FindProperty("attackDamage").floatValue;
            data.FindProperty("attackInterval").floatValue = intervalBase / attackSpeed;
            data.FindProperty("leavesPossessableCorpse").boolValue = true;
            data.FindProperty("corpseLifetime").floatValue = 10f;
            data.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, path);
        }

        private static BodyDefinition LoadBody(Spec spec)
        {
            string path = $"{DataRoot}/{spec.Body}.asset";
            var body = AssetDatabase.LoadAssetAtPath<BodyDefinition>(path);
            if (body == null) throw new FileNotFoundException(path);
            return body;
        }

        private static void UpdateWarrior()
        {
            string path = $"{PrefabRoot}/Enemy_Warrior.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var oldRenderer = root.GetComponent<SpriteRenderer>();
                var visual = root.transform.Find(VisualName);
                if (visual == null)
                {
                    var child = new GameObject(VisualName);
                    child.transform.SetParent(root.transform, false);
                    visual = child.transform;
                    child.layer = root.layer;
                }

                var renderer = visual.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = visual.gameObject.AddComponent<SpriteRenderer>();
                if (oldRenderer != null)
                {
                    renderer.sharedMaterial = oldRenderer.sharedMaterial;
                    renderer.sortingLayerID = oldRenderer.sortingLayerID;
                    renderer.sortingOrder = oldRenderer.sortingOrder;
                    UnityEngine.Object.DestroyImmediate(oldRenderer, true);
                }

                renderer.color = Color.white;
                renderer.sprite = FirstIdleSprite("knight");
                var animator = visual.GetComponent<Animator>();
                if (animator == null) animator = visual.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = LoadController("knight");
                animator.applyRootMotion = false;
                if (visual.GetComponent<EnemyAnimator2D>() == null) visual.gameObject.AddComponent<EnemyAnimator2D>();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void BuildVariant(Spec spec)
        {
            string path = $"{PrefabRoot}/{spec.Prefab}.prefab";
            string basePath = $"{PrefabRoot}/Enemy_Warrior.prefab";
            if (!File.Exists(path))
            {
                var baseAsset = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(baseAsset);
                try
                {
                    instance.name = spec.Prefab;
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }
            }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                root.name = spec.Prefab;
                SetReference(root.GetComponent<EnemyLifecycle2D>(), "definition",
                    AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"{DataRoot}/{spec.Definition}.asset"));
                SetReference(root.GetComponent<EnemyPossessableCorpseAdapter>(), "body", LoadBody(spec));

                if (spec.Ranged) UseRangedAttack(root);

                var collider = root.GetComponent<BoxCollider2D>();
                var colliderData = new SerializedObject(collider);
                colliderData.FindProperty("m_Size").vector2Value = spec.ColliderSize;
                colliderData.ApplyModifiedPropertiesWithoutUndo();

                var visual = root.transform.Find(VisualName);
                visual.localScale = new Vector3(spec.VisualScale, spec.VisualScale, 1f);
                SetReference(visual.GetComponent<Animator>(), "m_Controller", LoadController(spec.Kind));
                var rendererData = new SerializedObject(visual.GetComponent<SpriteRenderer>());
                rendererData.FindProperty("m_Sprite").objectReferenceValue = FirstIdleSprite(spec.Kind);
                rendererData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>근접 어댑터를 빼고 원거리 어댑터를 붙여 한 번의 공격에 이중 피해가 나지 않게 한다.</summary>
        private static void UseRangedAttack(GameObject root)
        {
            var melee = root.GetComponent<EnemyMeleeDamageAdapter>();
            if (melee != null) UnityEngine.Object.DestroyImmediate(melee);

            var ranged = root.GetComponent<EnemyRangedAttackAdapter>() ?? root.AddComponent<EnemyRangedAttackAdapter>();
            var projectile = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyProjectileBuilder.PrefabPath);
            if (projectile == null) throw new FileNotFoundException(EnemyProjectileBuilder.PrefabPath);
            SetReference(ranged, "projectilePrefab", projectile.GetComponent<EnemyProjectile2D>());
        }

        private static void SetReference(UnityEngine.Object target, string property, UnityEngine.Object value)
        {
            if (target == null) throw new InvalidOperationException("Missing component for " + property);
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AnimatorController LoadController(string kind)
        {
            string path = EnemyAnimationBuilder.ControllerPath(kind);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) throw new FileNotFoundException(path);
            return controller;
        }

        private static Sprite FirstIdleSprite(string kind)
        {
            return AssetDatabase.LoadAllAssetsAtPath(EnemyAnimationBuilder.SheetPath(kind, "idle"))
                .OfType<Sprite>().First(s => s.name == kind + "_idle_8dir_0");
        }
    }
}
