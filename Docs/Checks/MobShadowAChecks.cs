using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SoulShift.EditorTools;
using SoulShift.Enemies;
using SoulShift.Mobs;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 그림자 잡몹 A(#142) 점검: 정의 수치, 시트 임포트 기준, 컨트롤러, 프리팹 구성, 빙의 불가·시체 없음, 드롭 요청.
/// 먼저 Tools/SoulShift/Mobs/Build Shadow Mob A로 에셋을 만든 상태에서 실행한다.
/// </summary>
public static class MobShadowAChecks
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Vector2 Origin = new Vector2(19000f, 19000f);
    private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };
    private static readonly string[] FourKinds = { "Warrior", "Mage", "Assassin", "Golem" };
    private static int checks;

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporary);

        try
        {
            CheckDefinition();
            CheckSheetImport();
            CheckController();
            CheckPrefab();
            CheckNoCorpseNoPossession();
            CheckDropRequest();
            return $"Mob shadow A: {checks} checks PASS";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static void CheckDefinition()
    {
        var mob = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MobPrefabBuilder.DefinitionPath);
        Check(mob != null && mob.IsValid, "Mob definition is missing or invalid.");
        Check(mob.Id == "enemy.mob.shadow-a", "Mob definition id is wrong.");
        Check(!mob.LeavesPossessableCorpse, "Mob must not leave a possessable corpse.");
        Check(mob.AlwaysChase, "Mob should chase the player.");

        // 잡몹은 4종 적보다 약하다(기획서 13.2). 비교 대상 수치는 4종 적 정의 에셋에서 읽는다.
        var fours = FourKinds.Select(k => AssetDatabase.LoadAssetAtPath<EnemyDefinition>($"Assets/_Project/Data/Enemies/Enemy_{k}.asset")).ToArray();
        Check(fours.All(d => d != null), "A four-kind enemy definition is missing.");
        Check(mob.MaxHealth < fours.Min(d => d.MaxHealth), "Mob health is not lower than every normal enemy.");
        Check(mob.AttackDamage < fours.Min(d => d.AttackDamage), "Mob damage is not lower than every normal enemy.");
    }

    private static void CheckSheetImport()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(MobPrefabBuilder.SheetPath);
        Check(importer != null, "Mob sheet is missing.");
        Check(importer.spritePixelsPerUnit == 32f, "Mob sheet is not 32 PPU.");
        Check(importer.filterMode == FilterMode.Point, "Mob sheet is not Point filtered.");

        var sprites = AssetDatabase.LoadAllAssetsAtPath(MobPrefabBuilder.SheetPath).OfType<Sprite>().ToArray();
        Check(sprites.Length == 32, $"Mob sheet should have 32 sprites (8 directions x 4 frames), found {sprites.Length}.");
        Check(sprites.All(s => Mathf.Approximately(s.rect.width, 64f) && Mathf.Approximately(s.rect.height, 64f)),
            "Mob sprites are not 64x64.");
    }

    private static void CheckController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MobPrefabBuilder.ControllerPath);
        Check(controller != null, "Mob controller is missing.");
        var states = controller.layers[0].stateMachine.states.Select(s => s.state).ToDictionary(s => s.name);
        foreach (var direction in Directions)
        {
            Check(states.ContainsKey("Walk_" + direction) && states["Walk_" + direction].motion != null,
                "Walk_" + direction + " state is missing or has no clip.");
            Check(states.ContainsKey("Idle_" + direction) && states["Idle_" + direction].motion != null,
                "Idle_" + direction + " state is missing or has no clip.");
        }

        Check(!states.Keys.Any(n => n.StartsWith("Death_") || n.StartsWith("Corpse_")),
            "Mob controller must not have Death_/Corpse_ states.");
    }

    private static void CheckPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefabBuilder.PrefabPath);
        Check(prefab != null, "Mob prefab is missing.");
        var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MobPrefabBuilder.DefinitionPath);

        var lifecycle = prefab.GetComponent<EnemyLifecycle2D>();
        Check(lifecycle != null && lifecycle.Definition == definition, "Mob prefab does not use the mob definition.");
        Check(prefab.GetComponent<MobDropOnDeath>() != null, "Mob prefab has no MobDropOnDeath.");
        Check(prefab.layer == LayerMask.NameToLayer("Enemy"), "Mob prefab is not on the Enemy layer.");

        var collider = prefab.GetComponent<BoxCollider2D>();
        var fourColliders = FourKinds.Select(k =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/Enemy_{k}.prefab").GetComponent<BoxCollider2D>().size).ToArray();
        Check(collider.size.x < fourColliders.Min(s => s.x) && collider.size.y < fourColliders.Min(s => s.y),
            "Mob collider is not smaller than every normal enemy.");

        var visual = prefab.transform.Find("Visual");
        var animator = visual.GetComponent<Animator>();
        Check(animator.runtimeAnimatorController == AssetDatabase.LoadAssetAtPath<AnimatorController>(MobPrefabBuilder.ControllerPath),
            "Mob visual does not use the mob controller.");
        Check(visual.GetComponent<SpriteRenderer>().sprite != null
              && visual.GetComponent<SpriteRenderer>().sprite.name.StartsWith("mob_shadow_a"),
            "Mob visual sprite is not from the mob sheet.");
    }

    private static void CheckNoCorpseNoPossession()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefabBuilder.PrefabPath);
        var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MobPrefabBuilder.DefinitionPath);
        Check(!prefab.GetComponents<MonoBehaviour>().Any(mb => mb is IPossessableCorpse),
            "Mob prefab exposes a possessable corpse.");

        var mob = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        try
        {
            mob.transform.position = Origin;
            Wake(mob);
            var corpse = mob.GetComponent<EnemyCorpse>();
            Check(corpse != null && !corpse.Activate(definition), "Mob corpse was activated; it must disappear immediately.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mob);
        }
    }

    private static void CheckDropRequest()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefabBuilder.PrefabPath);
        var created = new List<UnityEngine.Object>();
        try
        {
            var mob = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            created.Add(mob);
            mob.transform.position = Origin;
            Wake(mob);
            var drop = mob.GetComponent<MobDropOnDeath>();

            Set(drop, "dropSettings", null); // The shipped prefab now has settings; explicitly test the missing-reference case.
            Check(!drop.RequestDrop(Origin, 0.1f), "Drop was requested without DropSettings.");

            var owner = new GameObject("MobDropCheckSystem");
            created.Add(owner);
            var system = owner.AddComponent<DropSystem>();
            var templateObject = new GameObject("MobDropCheckTemplate");
            created.Add(templateObject);
            templateObject.SetActive(false);
            Set(system, "itemPrefab", templateObject.AddComponent<DropItem>());

            var coin = Definition(created, DropKind.Coin, 7);
            var potion = Definition(created, DropKind.Potion, 3);
            var settings = ScriptableObject.CreateInstance<DropSettings>();
            created.Add(settings);
            Set(settings, "coin", coin);
            Set(settings, "potion", potion);
            Set(settings, "coinProbability", 0.5f);
            Set(drop, "dropSettings", settings);

            Check(!MobDropOnDeathWithoutSystem(created, settings), "Drop was requested without a DropSystem in the scene.");

            Check(drop.RequestDrop(Origin, 0.1f) && system.Count == 1, "Coin sample did not spawn one drop.");
            Check(drop.RequestDrop(Origin, 0.9f) && system.Count == 2, "Potion sample did not spawn a second drop.");
        }
        finally
        {
            for (int i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) UnityEngine.Object.DestroyImmediate(created[i]);
        }
    }

    // DropSystem을 만들기 전에 호출해 "시스템이 없으면 요청 실패"를 확인하려면 순서가 필요하므로,
    // 이미 만든 시스템을 잠시 끄고 확인한다.
    private static bool MobDropOnDeathWithoutSystem(List<UnityEngine.Object> created, DropSettings settings)
    {
        var system = created.OfType<GameObject>().First(g => g.name == "MobDropCheckSystem");
        var mob = created.OfType<GameObject>().First(g => g.GetComponent<MobDropOnDeath>() != null);
        system.SetActive(false);
        try
        {
            // 비활성 DropSystem은 TrySpawn을 거부한다. 요청은 false여야 한다.
            return mob.GetComponent<MobDropOnDeath>().RequestDrop(Origin, 0.1f);
        }
        finally
        {
            system.SetActive(true);
        }
    }

    private static DropDefinition Definition(List<UnityEngine.Object> created, DropKind kind, int amount)
    {
        var definition = ScriptableObject.CreateInstance<DropDefinition>();
        created.Add(definition);
        Set(definition, "kind", (int)kind);
        Set(definition, "amount", amount);
        return definition;
    }

    private static void Wake(GameObject target)
    {
        var behaviours = target.GetComponents<MonoBehaviour>();
        foreach (var mb in behaviours) Call(mb, "Awake");
        foreach (var mb in behaviours) Call(mb, "OnEnable");
    }

    private static void Call(object target, string method)
    {
        target.GetType().GetMethod(method, Instance)?.Invoke(target, null);
    }

    private static void Set(UnityEngine.Object target, string name, object value)
    {
        var serialized = new SerializedObject(target);
        var field = serialized.FindProperty(name);
        if (value is int integer) field.intValue = integer;
        else if (value is float number) field.floatValue = number;
        else field.objectReferenceValue = (UnityEngine.Object)value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
