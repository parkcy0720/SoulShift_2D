using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerSoulAutoAttackChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Vector2 Origin = new Vector2(15000f, 15000f);

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run auto attack checks.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = CreateBodyDefinition();
        var enemyDefinition = CreateEnemyDefinition();

        try
        {
            CheckNearestTargetAndCooldown(enemyDefinition);
            CheckOutOfRangeDoesNotStartCooldown(enemyDefinition);
            CheckCorpseIsIgnored(enemyDefinition);
            CheckPossessionStopsAttack(body, enemyDefinition);
            CheckPauseDoesNotAttack(enemyDefinition);
            CheckGameOverDoesNotAttack(enemyDefinition);
            CheckRealPrefabsAttack();
            return "Player soul auto attack: 22 checks PASS";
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

    private static void CheckNearestTargetAndCooldown(EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out _, out var attack);
        var near = CreateEnemy(definition, Origin + new Vector2(1f, 0f), objects);
        var far = CreateEnemy(definition, Origin + new Vector2(3f, 0f), objects);
        var outside = CreateEnemy(definition, Origin + new Vector2(6f, 0f), objects);
        int eventCount = 0;
        attack.AttackPerformed += _ => eventCount++;

        try
        {
            Physics2D.SyncTransforms();
            float before = Time.time;
            Check(attack.TryAttack(), "Soul did not attack an enemy inside its range.");
            Check(near.Health.CurrentHealth == 90f, "Nearest enemy did not take the temporary damage 10.");
            Check(far.Health.CurrentHealth == 100f, "Only the nearest enemy should be hit.");
            Check(outside.Health.CurrentHealth == 100f, "Enemy outside range took damage.");
            Check(eventCount == 1 && attack.LastAttackDirection.x > 0.9f,
                "AttackPerformed or LastAttackDirection was not updated once.");

            float nextAttackAt = (float)GetField(attack, "nextAttackAt");
            Check(Mathf.Abs(nextAttackAt - before - 1f) < 0.05f, "Cooldown did not use the 1 second interval.");
            Check(!attack.TryAttack() && near.Health.CurrentHealth == 90f && eventCount == 1,
                "Cooldown allowed a duplicate attack in the same interval.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckOutOfRangeDoesNotStartCooldown(EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out _, out var attack);
        var enemy = CreateEnemy(definition, Origin + new Vector2(6f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && (float)GetField(attack, "nextAttackAt") == 0f,
                "Attack without targets started the cooldown.");

            enemy.transform.position = Origin + new Vector2(2f, 0f);
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && enemy.Health.CurrentHealth == 90f,
                "Soul could not attack immediately after an empty attempt.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckCorpseIsIgnored(EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out _, out var attack);
        var corpse = CreateEnemy(definition, Origin + Vector2.right * 0.5f, objects);
        var alive = CreateEnemy(definition, Origin + Vector2.right * 2f, objects);
        try
        {
            Check(corpse.ApplyDamage(100f), "Failed to create corpse for attack check.");
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && alive.Health.CurrentHealth == 90f,
                "Soul skipped the living enemy behind a closer corpse.");

            var aliveObject = alive.gameObject;
            objects.Remove(aliveObject);
            DestroyAll(new List<GameObject> { aliveObject });
            SetField(attack, "nextAttackAt", 0f);
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack(), "Soul attacked a dead enemy corpse.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckPossessionStopsAttack(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out var state, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 1f, objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(state.EnterBody(body), "Failed to enter check body.");
            Check(!attack.TryAttack() && enemy.Health.CurrentHealth == 100f,
                "Soul attack kept working after possessing a body.");

            Check(state.LeaveBody(BodyLeaveReason.Voluntary), "Failed to leave body.");
            Check(state.Form == PlayerForm.Soul && attack.TryAttack() && enemy.Health.CurrentHealth == 90f,
                "Soul attack did not resume right after returning to soul (cooldown not cleared).");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckPauseDoesNotAttack(EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out _, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 1f, objects);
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

    private static void CheckGameOverDoesNotAttack(EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, out var state, out var attack);
        var enemy = CreateEnemy(definition, Origin + Vector2.right * 1f, objects);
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

    // 실제 Player·Enemy_Warrior 프리팹으로 확인한다. 프리팹 병합·직렬화 오류로 컴포넌트가 꺼지거나 레이어가 어긋나는 문제를 잡는다.
    private static void CheckRealPrefabsAttack()
    {
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
        var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
        Check(playerPrefab != null && enemyPrefab != null, "Player or Enemy_Warrior prefab is missing.");

        var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        var enemy = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
        try
        {
            player.transform.position = Origin;
            enemy.transform.position = Origin + Vector2.right * 2f;
            var soul = player.GetComponent<SoulAutoAttack>();
            Check(soul != null && soul.enabled, "Player prefab has no enabled SoulAutoAttack.");

            Wake(player);
            Wake(enemy);
            Physics2D.SyncTransforms();

            var health = enemy.GetComponentInChildren<SoulShift.Combat.IDamageable>();
            Check(health != null, "Enemy prefab has no IDamageable.");
            float before = health.CurrentHealth;
            Check(soul.TryAttack(), "Player prefab's soul attack did not hit the Enemy_Warrior prefab (check layers and component settings).");
            Check(health.CurrentHealth < before, "Enemy_Warrior prefab took no damage from the soul attack.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(player);
            UnityEngine.Object.DestroyImmediate(enemy);
            Physics2D.SyncTransforms();
        }
    }

    private static void Wake(GameObject target)
    {
        var behaviours = target.GetComponents<MonoBehaviour>();
        foreach (var mb in behaviours) Invoke(mb, "Awake");
        foreach (var mb in behaviours) Invoke(mb, "OnEnable");
    }

    private static GameObject CreatePlayer(
        List<GameObject> objects,
        out PlayerStateController state,
        out SoulAutoAttack attack)
    {
        var player = new GameObject("Soul auto attack check player");
        objects.Add(player);
        player.SetActive(false);
        player.transform.position = Origin;
        player.AddComponent<Rigidbody2D>();
        var movement = player.AddComponent<PlayerMovement>();
        state = player.AddComponent<PlayerStateController>();
        attack = player.AddComponent<SoulAutoAttack>();
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        Invoke(attack, "Awake");
        Invoke(attack, "OnEnable");

        // 점검용 적은 기본 레이어(0)에 있으므로 모든 레이어를 대상으로 연다.
        SetField(attack, "targetLayers", (LayerMask)(-1));
        Check(state.Form == PlayerForm.Soul, "Check player did not start as soul.");
        return player;
    }

    private static EnemyLifecycle2D CreateEnemy(
        EnemyDefinition definition,
        Vector2 position,
        List<GameObject> objects)
    {
        var enemy = new GameObject("Soul auto attack check enemy");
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
        data.FindProperty("id").stringValue = "soul.attack.check";
        data.FindProperty("displayName").stringValue = "Soul Attack Check";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 3f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static EnemyDefinition CreateEnemyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "enemy.soul-attack-check";
        data.FindProperty("displayName").stringValue = "Soul Attack Check";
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
