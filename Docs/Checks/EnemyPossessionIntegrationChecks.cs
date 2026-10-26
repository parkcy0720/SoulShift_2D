using System;
using System.Reflection;
using SoulShift.Combat;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyPossessionIntegrationChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var enemyDefinition = CreateEnemyDefinition();
        var bodyDefinition = CreateBodyDefinition();
        GameObject enemy = null;
        GameObject player = null;

        try
        {
            enemy = CreateEnemy(enemyDefinition, bodyDefinition, out var lifecycle, out var adapter);
            Check(!adapter.IsPossessable, "Living enemy was exposed as possessable.");

            Check(lifecycle.ApplyDamage(100f), "Lethal damage was rejected.");
            Check(adapter.IsPossessable, "Dead enemy was not exposed as possessable.");
            Check(ReferenceEquals(adapter.Body, bodyDefinition), "Body definition did not pass through the adapter.");
            Check(adapter.Position == (Vector2)enemy.transform.position, "Corpse position did not pass through the adapter.");

            player = CreatePlayer(out var possession);
            Physics2D.SyncTransforms();
            Check(ReferenceEquals(possession.FindNearestCorpse(), adapter), "PossessionSystem did not find the enemy corpse.");

            Check(adapter.TryConsume(), "Valid corpse consumption failed.");
            Check(!adapter, "Consumed corpse was not removed in Edit mode.");

            return "Enemy possession integration: 8 checks PASS";
        }
        finally
        {
            if (enemy) UnityEngine.Object.DestroyImmediate(enemy);
            if (player) UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemyDefinition);
            UnityEngine.Object.DestroyImmediate(bodyDefinition);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static GameObject CreateEnemy(
        EnemyDefinition definition,
        BodyDefinition body,
        out EnemyLifecycle2D lifecycle,
        out EnemyPossessableCorpseAdapter adapter)
    {
        var enemy = new GameObject("Enemy possession integration corpse");
        enemy.SetActive(false);
        enemy.transform.position = new Vector2(0.5f, 0f);
        enemy.AddComponent<Rigidbody2D>();
        enemy.AddComponent<CircleCollider2D>();
        enemy.AddComponent<EnemyHealth>();
        enemy.AddComponent<EnemyBrain2D>();
        enemy.AddComponent<EnemyCorpse>();
        lifecycle = enemy.AddComponent<EnemyLifecycle2D>();
        adapter = enemy.AddComponent<EnemyPossessableCorpseAdapter>();

        var adapterData = new SerializedObject(adapter);
        adapterData.FindProperty("body").objectReferenceValue = body;
        adapterData.ApplyModifiedPropertiesWithoutUndo();

        lifecycle.Configure(definition);
        enemy.SetActive(true);
        Invoke(adapter, "Awake");
        return enemy;
    }

    private static GameObject CreatePlayer(out PossessionSystem possession)
    {
        var player = new GameObject("Enemy possession integration player");
        player.SetActive(false);
        player.transform.position = Vector3.zero;
        player.AddComponent<Rigidbody2D>();
        var movement = player.AddComponent<PlayerMovement>();
        var state = player.AddComponent<PlayerStateController>();
        possession = player.AddComponent<PossessionSystem>();
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        Invoke(possession, "Awake");
        return player;
    }

    private static EnemyDefinition CreateEnemyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "enemy.integration";
        data.FindProperty("displayName").stringValue = "Integration Enemy";
        data.FindProperty("maxHealth").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 2f;
        data.FindProperty("detectionRange").floatValue = 6f;
        data.FindProperty("attackRange").floatValue = 1f;
        data.FindProperty("attackInterval").floatValue = 1f;
        data.FindProperty("leavesPossessableCorpse").boolValue = true;
        data.FindProperty("corpseLifetime").floatValue = 10f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static BodyDefinition CreateBodyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<BodyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "knight";
        data.FindProperty("displayName").stringValue = "기사";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 3f;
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
