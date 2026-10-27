using System;
using System.Reflection;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyMeleeDamageIntegrationChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Vector2 Origin = new Vector2(12000f, 12000f);

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run melee damage checks.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = CreateBodyDefinition();
        var enemyDefinition = CreateEnemyDefinition();

        try
        {
            CheckBodyDamageAndCooldown(body, enemyDefinition);
            CheckOutOfRange(body, enemyDefinition);
            CheckSoulInvincibility(body, enemyDefinition);
            CheckPause(body, enemyDefinition);
            CheckResubscribe(body, enemyDefinition);
            CheckDamageMultiplier(body, enemyDefinition);
            return "Enemy melee damage integration: 7 checks PASS";
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.DestroyImmediate(body);
            UnityEngine.Object.DestroyImmediate(enemyDefinition);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static void CheckBodyDamageAndCooldown(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, true, out var state);
        var enemy = CreateEnemy(definition, player.transform, Origin + Vector2.right * 0.5f, out var brain, out _);
        try
        {
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 90f, "Melee attack did not apply configured damage once.");
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 90f, "Attack cooldown allowed duplicate damage in the same interval.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static void CheckOutOfRange(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, true, out var state);
        var enemy = CreateEnemy(definition, player.transform, Origin + Vector2.right * 2f, out var brain, out _);
        try
        {
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 100f, "Out-of-range player received melee damage.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static void CheckSoulInvincibility(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, false, out var state);
        var enemy = CreateEnemy(definition, player.transform, Origin + Vector2.right * 0.5f, out var brain, out _);
        try
        {
            Invoke(brain, "FixedUpdate");
            Check(state.Form == PlayerForm.Soul && state.CurrentHp == 0f, "Soul received melee damage.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static void CheckPause(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, true, out var state);
        var enemy = CreateEnemy(definition, player.transform, Origin + Vector2.right * 0.5f, out var brain, out _);
        try
        {
            Time.timeScale = 0f;
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 100f, "Paused game applied melee damage.");
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static void CheckResubscribe(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, true, out var state);
        var enemy = CreateEnemy(
            definition,
            player.transform,
            Origin + Vector2.right * 0.5f,
            out var brain,
            out var adapter);
        try
        {
            Invoke(adapter, "OnDisable");
            Invoke(adapter, "OnEnable");
            Invoke(adapter, "OnEnable");
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 90f, "Re-enabled adapter subscribed more than once.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static void CheckDamageMultiplier(BodyDefinition body, EnemyDefinition definition)
    {
        var player = CreatePlayer(body, true, out var state);
        var enemy = CreateEnemy(definition, player.transform, Origin + Vector2.right * 0.5f, out var brain, out _);
        try
        {
            Check(enemy.GetComponent<EnemyLifecycle2D>().ApplyDifficulty(1f, 1.5f), "Valid difficulty was rejected.");
            Invoke(brain, "FixedUpdate");
            Check(state.CurrentHp == 85f, "Damage multiplier was not applied to melee damage.");
            Check(definition.AttackDamage == 10f, "Damage multiplier changed the shared EnemyDefinition.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(enemy);
            UnityEngine.Object.DestroyImmediate(player);
        }
    }

    private static GameObject CreatePlayer(BodyDefinition body, bool enterBody, out PlayerStateController state)
    {
        var player = new GameObject("Melee damage check player");
        player.SetActive(false);
        player.transform.position = Origin;
        player.AddComponent<Rigidbody2D>();
        var movement = player.AddComponent<PlayerMovement>();
        state = player.AddComponent<PlayerStateController>();
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        if (enterBody)
        {
            Check(state.EnterBody(body), "Failed to enter test body.");
        }

        return player;
    }

    private static GameObject CreateEnemy(
        EnemyDefinition definition,
        Transform target,
        Vector2 position,
        out EnemyBrain2D brain,
        out EnemyMeleeDamageAdapter adapter)
    {
        var enemy = new GameObject("Melee damage check enemy");
        enemy.SetActive(false);
        enemy.transform.position = position;
        enemy.AddComponent<Rigidbody2D>();
        enemy.AddComponent<CircleCollider2D>();
        enemy.AddComponent<EnemyHealth>();
        brain = enemy.AddComponent<EnemyBrain2D>();
        enemy.AddComponent<EnemyCorpse>();
        var lifecycle = enemy.AddComponent<EnemyLifecycle2D>();
        adapter = enemy.AddComponent<EnemyMeleeDamageAdapter>();
        lifecycle.Configure(definition, target);
        enemy.SetActive(true);
        Invoke(adapter, "Awake");
        Invoke(adapter, "OnEnable");
        return enemy;
    }

    private static BodyDefinition CreateBodyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<BodyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "knight.check";
        data.FindProperty("displayName").stringValue = "Knight Check";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 3f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static EnemyDefinition CreateEnemyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "enemy.melee-check";
        data.FindProperty("displayName").stringValue = "Melee Check";
        data.FindProperty("maxHealth").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 2f;
        data.FindProperty("detectionRange").floatValue = 6f;
        data.FindProperty("attackRange").floatValue = 1f;
        data.FindProperty("attackDamage").floatValue = 10f;
        data.FindProperty("attackInterval").floatValue = 1f;
        data.FindProperty("leavesPossessableCorpse").boolValue = true;
        data.FindProperty("corpseLifetime").floatValue = 10f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, Private)?.Invoke(target, null);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
