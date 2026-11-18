using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerAssassinAutoAttackChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string AssassinAssetPath = "Assets/_Project/Data/Enemies/Body_Assassin.asset";
    private static readonly Vector2 Origin = new Vector2(16000f, 16000f);

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run auto attack checks.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        CheckAuthoredAssets();
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = CreateBodyDefinition();
        var enemyDefinition = CreateEnemyDefinition();

        try
        {
            CheckStabHitsOnlyNearest(body, enemyDefinition);
            CheckEqualDistanceSelectionIsStable(body, enemyDefinition);
            CheckNoTargetDoesNotStartCooldown(body, enemyDefinition);
            CheckCorpseIsSkipped(body, enemyDefinition);
            CheckSoulDoesNotAttack(body, enemyDefinition);
            CheckPauseDoesNotAttack(body, enemyDefinition);
            CheckGameOverDoesNotAttack(body, enemyDefinition);
            return "Player assassin auto attack: 16 checks PASS";
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.DestroyImmediate(body);
            UnityEngine.Object.DestroyImmediate(enemyDefinition);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static void CheckAuthoredAssets()
    {
        var body = AssetDatabase.LoadAssetAtPath<BodyDefinition>(AssassinAssetPath);
        Check(body != null
              && body.Id == "assassin"
              && body.BasicAttackKind == BodyBasicAttackKind.Stab
              && body.MaxHp == 120f
              && Mathf.Approximately(body.MoveSpeed, 6f)
              && body.AttackDamage == 10f
              && body.AttackSpeed == 10f
              && Mathf.Approximately(body.AttackIntervalSeconds, 1f)
              && Mathf.Approximately(body.AttackRange, 2.5f)
              && body.HasUsableBasicAttack,
            "Authored assassin data does not match the #251 balance values "
            + "(HP 120, move 6, damage 10, attack speed 10, interval 1s).");

        var scene = EditorSceneManager.OpenScene(
            "Assets/Scenes/Test/PlayerCombatTest.unity",
            OpenSceneMode.Additive);
        try
        {
            var roots = scene.GetRootGameObjects();
            var player = roots.FirstOrDefault(root => root.name == "Player");
            var keys = player == null ? null : player.GetComponent<PlayerTestBodyKeys>();
            var third = keys == null
                ? null
                : new SerializedObject(keys).FindProperty("thirdTestBody").objectReferenceValue;
            Check(player != null
                  && player.GetComponent<PlayerAutoAttackController>() != null
                  && third == body,
                "PlayerCombatTest scene does not expose the assassin body on the H key.");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void CheckStabHitsOnlyNearest(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack);
        var nearest = CreateEnemy(definition, Origin + new Vector2(0.5f, 0f), objects);
        var sameDirection = CreateEnemy(definition, Origin + new Vector2(0.75f, 0.05f), objects);
        var behind = CreateEnemy(definition, Origin + new Vector2(-0.6f, 0f), objects);
        var outsideRange = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        int eventHitCount = 0;
        int eventCount = 0;
        attack.AttackPerformed += info =>
        {
            eventHitCount = info.HitCount;
            eventCount++;
        };

        try
        {
            Physics2D.SyncTransforms();
            float before = Time.time;
            Check(attack.TryAttack(), "Assassin did not stab an enemy inside its range.");
            Check(nearest.Health.CurrentHealth == 85f && attack.LastHitCount == 1
                  && eventHitCount == 1 && eventCount == 1,
                "Stab did not damage the nearest enemy exactly once.");
            Check(attack.LastAttackDirection.x > 0.9f, "Stab did not face the nearest enemy.");
            Check(sameDirection.Health.CurrentHealth == 100f && behind.Health.CurrentHealth == 100f
                  && outsideRange.Health.CurrentHealth == 100f,
                "Stab damaged an enemy other than the nearest one.");

            float nextAttackAt = (float)GetField(attack, "nextAttackAt");
            Check(Mathf.Abs(nextAttackAt - before - 2f) < 0.05f,
                "Assassin cooldown did not use the converted 2 second interval.");
            Check(!attack.TryAttack() && nearest.Health.CurrentHealth == 85f && eventCount == 1,
                "Cooldown allowed a duplicate stab in the same interval.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckEqualDistanceSelectionIsStable(BodyDefinition body, EnemyDefinition definition)
    {
        Check(StabEqualDistancePair(body, definition, false) == "left"
              && StabEqualDistancePair(body, definition, true) == "left",
            "Equal-distance stab target depended on creation order.");
    }

    private static string StabEqualDistancePair(BodyDefinition body, EnemyDefinition definition, bool leftFirst)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack);
        EnemyLifecycle2D left;
        EnemyLifecycle2D right;
        if (leftFirst)
        {
            left = CreateEnemy(definition, Origin + new Vector2(-0.5f, 0f), objects);
            right = CreateEnemy(definition, Origin + new Vector2(0.5f, 0f), objects);
        }
        else
        {
            right = CreateEnemy(definition, Origin + new Vector2(0.5f, 0f), objects);
            left = CreateEnemy(definition, Origin + new Vector2(-0.5f, 0f), objects);
        }

        try
        {
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && attack.LastHitCount == 1, "Assassin did not stab equal-distance enemies.");
            if (left.Health.CurrentHealth == 85f && right.Health.CurrentHealth == 100f) return "left";
            if (right.Health.CurrentHealth == 85f && left.Health.CurrentHealth == 100f) return "right";
            return "invalid";
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckNoTargetDoesNotStartCooldown(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack);
        var enemy = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && (float)GetField(attack, "nextAttackAt") == 0f,
                "Stab without targets started the cooldown.");

            enemy.transform.position = Origin + new Vector2(0.6f, 0f);
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && enemy.Health.CurrentHealth == 85f,
                "Assassin could not stab immediately after an empty attempt.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckCorpseIsSkipped(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack);
        var corpse = CreateEnemy(definition, Origin + Vector2.right * 0.4f, objects);
        var alive = CreateEnemy(definition, Origin + Vector2.left * 0.7f, objects);
        try
        {
            Check(corpse.ApplyDamage(100f), "Failed to create corpse for attack check.");
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && attack.LastHitCount == 1 && alive.Health.CurrentHealth == 85f
                  && attack.LastAttackDirection.x < -0.9f,
                "Stab chose a nearer corpse instead of the nearest living enemy.");

            var aliveObject = alive.gameObject;
            objects.Remove(aliveObject);
            DestroyAll(new List<GameObject> { aliveObject });
            SetField(attack, "nextAttackAt", 0f);
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack(), "Stab selected a dead enemy corpse.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckSoulDoesNotAttack(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, false, objects, out _, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 0.4f, objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && enemy.Health.CurrentHealth == 100f, "Soul form attacked an enemy.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckPauseDoesNotAttack(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 0.4f, objects);
        try
        {
            Time.timeScale = 0f;
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && enemy.Health.CurrentHealth == 100f, "Paused game attacked an enemy.");
        }
        finally
        {
            Time.timeScale = 1f;
            DestroyAll(objects);
        }
    }

    private static void CheckGameOverDoesNotAttack(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out var state, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 0.4f, objects);
        try
        {
            SetField(state, "gameOverRequested", true);
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && enemy.Health.CurrentHealth == 100f,
                "Game-over player attacked an enemy.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static GameObject CreatePlayer(
        BodyDefinition body,
        bool enterBody,
        List<GameObject> objects,
        out PlayerStateController state,
        out PlayerAutoAttackController attack)
    {
        var player = new GameObject("Assassin auto attack check player");
        objects.Add(player);
        player.SetActive(false);
        player.transform.position = Origin;
        player.AddComponent<Rigidbody2D>();
        var movement = player.AddComponent<PlayerMovement>();
        state = player.AddComponent<PlayerStateController>();
        attack = player.AddComponent<PlayerAutoAttackController>();
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        Invoke(attack, "Awake");
        Invoke(attack, "OnEnable");
        if (enterBody)
        {
            Check(state.EnterBody(body), "Failed to enter assassin body.");
        }

        return player;
    }

    private static EnemyLifecycle2D CreateEnemy(
        EnemyDefinition definition,
        Vector2 position,
        List<GameObject> objects)
    {
        var enemy = new GameObject("Assassin auto attack check enemy");
        objects.Add(enemy);
        enemy.SetActive(false);
        enemy.transform.position = position;
        enemy.AddComponent<Rigidbody2D>();
        enemy.AddComponent<CircleCollider2D>().radius = 0.2f;
        enemy.AddComponent<EnemyHealth>();
        enemy.AddComponent<EnemyBrain2D>();
        enemy.AddComponent<EnemyCorpse>();
        var lifecycle = enemy.AddComponent<EnemyLifecycle2D>();
        lifecycle.Configure(definition);
        enemy.SetActive(true);
        return lifecycle;
    }

    private static BodyDefinition CreateBodyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<BodyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "assassin.check";
        data.FindProperty("displayName").stringValue = "Assassin Check";
        data.FindProperty("maxHp").floatValue = 70f;
        data.FindProperty("moveSpeed").floatValue = 3.9f;
        data.FindProperty("basicAttackKind").enumValueIndex = (int)BodyBasicAttackKind.Stab;
        data.FindProperty("attackDamage").floatValue = 15f;
        data.FindProperty("attackSpeed").floatValue = 5f;
        data.FindProperty("attackIntervalBase").floatValue = 10f;
        data.FindProperty("attackRange").floatValue = 1f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static EnemyDefinition CreateEnemyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "enemy.assassin-attack-check";
        data.FindProperty("displayName").stringValue = "Assassin Attack Check";
        data.FindProperty("maxHealth").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 0f;
        data.FindProperty("detectionRange").floatValue = 6f;
        data.FindProperty("attackRange").floatValue = 0.1f;
        data.FindProperty("attackDamage").floatValue = 10f;
        data.FindProperty("attackInterval").floatValue = 1f;
        data.FindProperty("leavesPossessableCorpse").boolValue = true;
        data.FindProperty("corpseLifetime").floatValue = 10f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static void DestroyAll(List<GameObject> objects)
    {
        for (int i = objects.Count - 1; i >= 0; i--)
        {
            if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
        }

        Physics2D.SyncTransforms();
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, Private)?.Invoke(target, null);
    }

    private static object GetField(object target, string name)
    {
        return target.GetType().GetField(name, Private)?.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, Private)?.SetValue(target, value);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
