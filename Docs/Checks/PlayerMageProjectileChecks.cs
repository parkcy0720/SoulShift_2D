using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Integration;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerMageProjectileChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Step = 0.02f;
    private static readonly Vector2 Origin = new Vector2(15000f, 15000f);
    private static int passed;

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run projectile checks.");
        Check(GameFlow.Instance == null, "Run in Edit mode without a GameFlow instance.");

        passed = 0;
        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        CheckAuthoredAssets();
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = CreateBodyDefinition();
        var enemyDefinition = CreateEnemyDefinition();

        try
        {
            CheckFireAndHitOnce(body, enemyDefinition);
            CheckRandomPickerChoosesTarget(body, enemyDefinition);
            CheckOutOfRangeDoesNotFire(body, enemyDefinition);
            CheckBoundaryRemovesProjectile(body);
            CheckLifetimeRemovesProjectile(body);
            CheckNoHitBeyondRemainingLifetime(body, enemyDefinition);
            CheckNoHitBeyondBoundary(body, enemyDefinition);
            CheckHitInsideEffectiveSegmentOnce(body, enemyDefinition);
            CheckObstacleDoesNotBlock(body, enemyDefinition);
            CheckPauseStopsProjectile(body, enemyDefinition);
            CheckRunResetClearsProjectiles(body);
            CheckPoolDoesNotGrow(body, enemyDefinition);
            CheckBlockedStates(body, enemyDefinition);
            CheckDirectionRows();
            CheckProjectileHitEvent(body, enemyDefinition);
            CheckProjectileEndEvents(body);
            CheckCallbackReentrancy(body, enemyDefinition);
            CheckDirectionalSprites(body);
            return $"Player mage projectile: {passed} checks PASS";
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
        var body = AssetDatabase.LoadAssetAtPath<BodyDefinition>(
            "Assets/_Project/Data/Enemies/Body_Mage.asset");
        Check(body != null
              && body.Id == "mage"
              && body.BasicAttackKind == BodyBasicAttackKind.RandomProjectile
              && body.AttackDamage == 7f
              && body.AttackSpeed == 13f
              && Mathf.Approximately(body.AttackIntervalSeconds, 10f / 13f)
              && body.AttackRange > 0f
              && body.HasUsableBasicAttack,
            "Authored mage attack data is incomplete.");
        Pass();

        var scene = EditorSceneManager.OpenScene(
            "Assets/Scenes/Test/PlayerCombatTest.unity",
            OpenSceneMode.Additive);
        try
        {
            var player = scene.GetRootGameObjects().FirstOrDefault(root => root.name == "Player");
            var hotkey = player != null ? player.GetComponent<PlayerTestBodyHotkey>() : null;
            var hotkeyBody = hotkey != null ? new SerializedObject(hotkey).FindProperty("body").objectReferenceValue : null;
            Check(player != null
                  && player.GetComponent<PlayerAutoAttackController>() != null
                  && player.GetComponent<PlayerProjectileLauncher>() != null
                  && hotkeyBody == body,
                "PlayerCombatTest scene is not wired for the mage body.");
            Pass();
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void CheckFireAndHitOnce(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var enemy = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        int events = 0;
        attack.AttackPerformed += _ => events++;
        try
        {
            Physics2D.SyncTransforms();
            Check(attack.TryAttack() && launcher.ActiveCount == 1 && events == 1,
                "Mage did not fire at an enemy in range.");
            Check(attack.LastAttackDirection.x > 0.99f, "Projectile was not aimed at the target.");
            Check(enemy.Health.CurrentHealth == 100f, "Damage was applied before the projectile arrived.");
            Pass();

            Check(!attack.TryAttack() && launcher.ActiveCount == 1, "Cooldown allowed a second projectile.");
            Pass();

            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);
            Check(enemy.Health.CurrentHealth == 93f, "Projectile hit did not apply 7 damage exactly once.");
            Pass();

            StepFor(launcher, 0.5f);
            Check(enemy.Health.CurrentHealth == 93f, "Projectile damaged the enemy again after release.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckRandomPickerChoosesTarget(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var right = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        var up = CreateEnemy(definition, Origin + new Vector2(0f, 2f), objects);
        CreateEnemy(definition, Origin + new Vector2(-30f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            int seenCount = -1;
            attack.SetProjectileTargetPicker(count =>
            {
                seenCount = count;
                return count - 1;
            });
            Check(attack.TryAttack() && seenCount == 2, "Picker did not receive only in-range targets.");
            var firstDirection = attack.LastAttackDirection;
            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);

            SetField(attack, "nextAttackAt", 0f);
            attack.SetProjectileTargetPicker(_ => 0);
            Check(attack.TryAttack(), "Second shot did not fire.");
            var secondDirection = attack.LastAttackDirection;
            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);

            Check(Vector2.Dot(firstDirection, secondDirection) < 0.1f
                  && right.Health.CurrentHealth == 93f && up.Health.CurrentHealth == 93f,
                "Different picker results did not hit different targets.");
            Pass();
        }
        finally
        {
            attack.SetProjectileTargetPicker(null);
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckOutOfRangeDoesNotFire(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var enemy = CreateEnemy(definition, Origin + new Vector2(body.AttackRange + 1f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && launcher.ActiveCount == 0, "Mage fired at an out-of-range enemy.");

            enemy.transform.position = Origin + new Vector2(2f, 0f);
            Physics2D.SyncTransforms();
            Check(attack.TryAttack(), "A shot without a target started the cooldown.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckBoundaryRemovesProjectile(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        CreateBounds(launcher, objects);
        try
        {
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, 0.1f);
            Check(launcher.ActiveCount == 1, "Projectile was removed inside the playable area.");
            StepFor(launcher, 0.1f);
            Check(launcher.ActiveCount == 0, "Projectile outside the map boundary was not removed.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckLifetimeRemovesProjectile(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        float lifetime = GetField<float>(launcher, "maxLifetime");
        try
        {
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, lifetime + Step);
            Check(launcher.ActiveCount == 0, "Projectile outlived its max lifetime.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckNoHitBeyondRemainingLifetime(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        var enemy = CreateEnemy(definition, Origin + new Vector2(0.6f, 0f), objects);
        SetField(launcher, "projectileSpeed", 8f);
        SetField(launcher, "maxLifetime", 0.01f);
        try
        {
            Physics2D.SyncTransforms();
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(0.1f);
            Check(launcher.ActiveCount == 0, "Projectile outlived its remaining lifetime.");
            Check(enemy.Health.CurrentHealth == 100f,
                "Projectile hit a target beyond the distance its remaining lifetime allows.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckNoHitBeyondBoundary(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        var bounds = CreateBounds(launcher, objects);
        var enemy = CreateEnemy(definition, Origin + new Vector2(1.4f, 0f), objects);
        SetField(launcher, "projectileSpeed", 8f);
        try
        {
            Check(bounds.PlayableArea.xMax == Origin.x + 1f, "Check boundary is not at x = 1.");
            Physics2D.SyncTransforms();
            Check(launcher.Launch(Origin + new Vector2(0.8f, 0f), Vector2.right, new DamageInfo(7f)),
                "Launch failed.");
            launcher.Step(0.1f);
            Check(launcher.ActiveCount == 0, "Projectile that reached the boundary was not removed.");
            Check(enemy.Health.CurrentHealth == 100f, "Projectile hit a target beyond the map boundary.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckHitInsideEffectiveSegmentOnce(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        CreateBounds(launcher, objects);
        var byLifetime = CreateEnemy(definition, Origin + new Vector2(0.35f, 0f), objects);
        var byBoundary = CreateEnemy(definition, Origin + new Vector2(0.95f, 0f), objects);
        SetField(launcher, "projectileSpeed", 8f);
        try
        {
            Physics2D.SyncTransforms();

            // 수명이 짧아 0.08유닛만 날 수 있어도 그 안에 닿는 대상은 맞힌다.
            SetField(launcher, "maxLifetime", 0.01f);
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(0.1f);
            Check(launcher.ActiveCount == 0 && byLifetime.Health.CurrentHealth == 93f,
                "Target inside the lifetime segment was not hit exactly once.");

            // 경계까지 0.2유닛만 남아도 그 안에 닿는 대상은 맞힌다.
            SetField(launcher, "maxLifetime", 1f);
            Check(launcher.Launch(Origin + new Vector2(0.8f, 0f), Vector2.right, new DamageInfo(7f)),
                "Launch failed.");
            launcher.Step(0.1f);
            Check(launcher.ActiveCount == 0 && byBoundary.Health.CurrentHealth == 93f,
                "Target inside the boundary segment was not hit exactly once.");

            launcher.Step(0.5f);
            Check(byLifetime.Health.CurrentHealth == 93f && byBoundary.Health.CurrentHealth == 93f,
                "A target was damaged again after its projectile was released.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static MapBounds CreateBounds(PlayerProjectileLauncher launcher, List<GameObject> objects)
    {
        var map = new GameObject("Projectile check map bounds");
        objects.Add(map);
        var bounds = map.AddComponent<MapBounds>();
        bounds.Configure(
            new Rect(Origin.x - 20f, Origin.y - 20f, 40f, 40f),
            new Rect(Origin.x - 1f, Origin.y - 1f, 2f, 2f));
        SetField(launcher, "mapBounds", bounds);
        return bounds;
    }

    private static void CheckObstacleDoesNotBlock(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var obstacle = new GameObject("Projectile check obstacle");
        objects.Add(obstacle);
        obstacle.transform.position = Origin + new Vector2(1f, 0f);
        obstacle.AddComponent<BoxCollider2D>().size = new Vector2(0.4f, 2f);
        var enemy = CreateEnemy(definition, Origin + new Vector2(2.5f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(attack.TryAttack(), "Mage did not fire past an obstacle.");
            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);
            Check(enemy.Health.CurrentHealth == 93f, "Obstacle blocked the projectile.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckPauseStopsProjectile(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var enemy = CreateEnemy(definition, Origin + new Vector2(3f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(attack.TryAttack(), "Mage did not fire before pause.");
            StepFor(launcher, 0.04f);
            var before = launcher.GetActivePosition(0);

            Time.timeScale = 0f;
            for (int i = 0; i < 10; i++) Invoke(launcher, "Update");
            Check(launcher.ActiveCount == 1 && launcher.GetActivePosition(0) == before
                  && enemy.Health.CurrentHealth == 100f,
                "Projectile moved or hit while paused.");
            Check(!attack.TryAttack(), "Paused mage fired a projectile.");
            Pass();

            Time.timeScale = 1f;
            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);
            Check(enemy.Health.CurrentHealth == 93f, "Projectile did not resume after pause.");
            Pass();
        }
        finally
        {
            Time.timeScale = 1f;
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckRunResetClearsProjectiles(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var flowObject = new GameObject("Projectile check GameFlow");
        objects.Add(flowObject);
        flowObject.SetActive(false);
        var flow = flowObject.AddComponent<GameFlow>();
        SetField(flow, "logTransitions", false);
        Invoke(flow, "Awake");
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        try
        {
            Invoke(launcher, "OnEnable");
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f))
                  && launcher.Launch(Origin, Vector2.up, new DamageInfo(7f))
                  && launcher.ActiveCount == 2,
                "Launch failed before run reset.");
            Check(flow.StartGame() && launcher.ActiveCount == 0, "Run reset left projectiles behind.");
            Pass();
        }
        finally
        {
            Invoke(launcher, "OnDisable");
            Invoke(flow, "OnDestroy");
            Time.timeScale = 1f;
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckPoolDoesNotGrow(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out var attack, out var launcher);
        var definitionHealth = 100f;
        var enemy = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            for (int shot = 0; shot < 12; shot++)
            {
                SetField(attack, "nextAttackAt", 0f);
                Check(attack.TryAttack(), "Repeated shot did not fire.");
                StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);
            }

            Check(enemy.Health.CurrentHealth == definitionHealth - 7f * 12f, "Repeated shots did not each hit once.");
            Check(launcher.CreatedCount == 1, "Projectile pool kept creating objects.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckBlockedStates(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, false, objects, out _, out var soulAttack, out var soulLauncher);
        CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        try
        {
            Physics2D.SyncTransforms();
            Check(!soulAttack.TryAttack() && soulLauncher.ActiveCount == 0, "Soul form fired a projectile.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, soulLauncher);
        }

        objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out var state, out var attack, out var launcher);
        CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        try
        {
            SetField(state, "gameOverRequested", true);
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && launcher.ActiveCount == 0, "Game-over player fired a projectile.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }

        objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out attack, out launcher);
        var corpse = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        try
        {
            Check(corpse.ApplyDamage(100f), "Failed to create corpse for projectile check.");
            Physics2D.SyncTransforms();
            Check(!attack.TryAttack() && launcher.ActiveCount == 0, "Mage targeted a corpse.");

            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, 0.5f);
            Check(corpse.Health.CurrentHealth == 0f && !corpse.Health.IsAlive,
                "Projectile damaged a corpse.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private const string SheetPath =
        "Assets/_Project/Art/Characters/Generated/BasicAttack_v1/mage_projectile_8dir.png";

    private static Vector2 FromAngle(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private static void CheckDirectionRows()
    {
        // 행 순서 S,SW,W,NW,N,NE,E,SE 의 중심각(도).
        float[] centers = { -90f, -135f, 180f, 135f, 90f, 45f, 0f, -45f };
        for (int row = 0; row < centers.Length; row++)
        {
            Check(PlayerProjectileLauncher.DirectionRow(FromAngle(centers[row])) == row,
                $"Center angle {centers[row]} did not select row {row}.");
            Check(PlayerProjectileLauncher.DirectionRow(FromAngle(centers[row] + 22f)) == row
                  && PlayerProjectileLauncher.DirectionRow(FromAngle(centers[row] - 22f)) == row,
                $"Angles within 22 degrees of {centers[row]} left row {row}.");
        }

        // 경계 바로 안쪽/바깥쪽: E(0도)와 NE(45도) 사이 22.5도, S(-90)와 SE(-45) 사이 -67.5도, 180도 부근.
        Check(PlayerProjectileLauncher.DirectionRow(FromAngle(22.4f)) == 6
              && PlayerProjectileLauncher.DirectionRow(FromAngle(22.6f)) == 5,
            "E/NE boundary at 22.5 degrees is wrong.");
        Check(PlayerProjectileLauncher.DirectionRow(FromAngle(-67.4f)) == 7
              && PlayerProjectileLauncher.DirectionRow(FromAngle(-67.6f)) == 0,
            "SE/S boundary at -67.5 degrees is wrong.");
        Check(PlayerProjectileLauncher.DirectionRow(FromAngle(157.6f)) == 2
              && PlayerProjectileLauncher.DirectionRow(FromAngle(157.4f)) == 3,
            "W/NW boundary at 157.5 degrees is wrong.");
        Check(PlayerProjectileLauncher.DirectionRow(new Vector2(-1f, 0.0001f)) == 2
              && PlayerProjectileLauncher.DirectionRow(new Vector2(-1f, -0.0001f)) == 2,
            "Directions on both sides of the 180 degree seam must both be W.");
        Check(PlayerProjectileLauncher.DirectionRow(new Vector2(0f, 5f)) == 4
              && PlayerProjectileLauncher.DirectionRow(new Vector2(0f, -5f)) == 0,
            "Non-unit directions selected the wrong row.");
        Pass();
    }

    private static void CheckProjectileHitEvent(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        var enemy = CreateEnemy(definition, Origin + new Vector2(2f, 0f), objects);
        var positions = new List<Vector2>();
        Action<Vector2> handler = positions.Add;
        try
        {
            Physics2D.SyncTransforms();
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, 0.1f);
            Check(positions.Count == 0, "Event fired before any projectile ended (no subscriber yet).");

            launcher.ProjectileHit += handler;
            StepUntil(launcher, () => launcher.ActiveCount == 0, 2f);
            Check(positions.Count == 1, "Hit did not raise ProjectileHit exactly once.");
            Check(enemy.Health.CurrentHealth == 93f, "Projectile did not damage the enemy.");
            Check(Mathf.Abs(positions[0].y - Origin.y) < 0.01f
                  && positions[0].x > Origin.x + 1.3f && positions[0].x < Origin.x + 2f,
                $"Hit position {positions[0]} is not at the enemy.");
            StepFor(launcher, 0.5f);
            Check(positions.Count == 1, "ProjectileHit fired again after the projectile was released.");
            Pass();

            // ClearAll(런 초기화)로 정리될 때는 알리지 않는다.
            Check(launcher.Launch(Origin, Vector2.up, new DamageInfo(7f)), "Launch failed.");
            launcher.ClearAll();
            Check(positions.Count == 1, "ClearAll raised ProjectileHit.");
            Pass();
        }
        finally
        {
            launcher.ProjectileHit -= handler;
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckProjectileEndEvents(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        var positions = new List<Vector2>();
        Action<Vector2> handler = positions.Add;
        launcher.ProjectileHit += handler;
        try
        {
            // 수명 종료: 빈 공간에서 정확히 1회, 이동한 거리만큼 떨어진 위치.
            float lifetime = GetField<float>(launcher, "maxLifetime");
            float speed = GetField<float>(launcher, "projectileSpeed");
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, lifetime + Step);
            Check(launcher.ActiveCount == 0 && positions.Count == 1, "Lifetime end did not raise ProjectileHit once.");
            Check(Mathf.Abs((positions[0] - Origin).magnitude - speed * lifetime) < 0.2f
                  && positions[0].x < Origin.x,
                $"Lifetime-end position {positions[0]} is wrong.");
            StepFor(launcher, 0.5f);
            Check(positions.Count == 1, "Lifetime end raised ProjectileHit more than once.");
            Pass();

            // 맵 경계 제거도 소멸로 1회 알린다. 위치는 경계(x = Origin.x + 1) 근처.
            positions.Clear();
            CreateBounds(launcher, objects);
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, 0.3f);
            Check(launcher.ActiveCount == 0 && positions.Count == 1, "Boundary removal did not raise ProjectileHit once.");
            Check(Mathf.Abs(positions[0].x - (Origin.x + 1f)) < 0.01f, $"Boundary position {positions[0]} is wrong.");
            Pass();

            // 구독자가 없어도 오류 없이 제거된다.
            launcher.ProjectileHit -= handler;
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f)), "Launch failed.");
            StepFor(launcher, lifetime + Step);
            Check(launcher.ActiveCount == 0, "Projectile without subscribers was not removed.");
            Pass();
        }
        finally
        {
            launcher.ProjectileHit -= handler;
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckCallbackReentrancy(BodyDefinition body, EnemyDefinition definition)
    {
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        int events = 0;
        Action<Vector2> clearAll = _ => { events++; launcher.ClearAll(); };
        try
        {
            // 콜백에서 ClearAll을 불러도 투사체가 여러 발인 Step이 예외 없이 끝나야 한다(수명 종료).
            launcher.ProjectileHit += clearAll;
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f))
                  && launcher.Launch(Origin, Vector2.up, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(2f);
            Check(launcher.ActiveCount == 0 && events >= 1, "ClearAll in a lifetime-end callback left projectiles or skipped the event.");
            Pass();

            // 맵 경계 제거.
            events = 0;
            CreateBounds(launcher, objects);
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f))
                  && launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(2f);
            Check(launcher.ActiveCount == 0 && events >= 1, "ClearAll in a boundary callback left projectiles or skipped the event.");
            Pass();

            // 적중.
            events = 0;
            var enemy = CreateEnemy(definition, Origin + new Vector2(-0.6f, 0f), objects);
            Physics2D.SyncTransforms();
            Check(launcher.Launch(Origin, Vector2.left, new DamageInfo(7f))
                  && launcher.Launch(Origin, Vector2.left, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(0.1f);
            Check(launcher.ActiveCount == 0 && events >= 1 && enemy.Health.CurrentHealth < 100f,
                "ClearAll in a hit callback left projectiles or skipped the event.");
            Pass();
            launcher.ProjectileHit -= clearAll;

            // 콜백에서 재발사: 새 투사체는 이번 Step에서 사라지거나 움직이지 않고, 기존 투사체의 이벤트는 투사체당 1회다.
            var positions = new List<Vector2>();
            bool relaunched = false;
            Action<Vector2> relaunch = position =>
            {
                positions.Add(position);
                if (!relaunched)
                {
                    relaunched = true;
                    launcher.Launch(Origin, Vector2.up, new DamageInfo(7f));
                }
            };
            launcher.ProjectileHit += relaunch;
            Check(launcher.Launch(Origin + new Vector2(0f, 5f), Vector2.up, new DamageInfo(7f))
                  && launcher.Launch(Origin + new Vector2(0f, 6f), Vector2.up, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(2f);
            Check(positions.Count == 2, $"Relaunch callback saw {positions.Count} events instead of one per projectile.");
            Check(launcher.ActiveCount == 1, "Projectile launched inside a callback was lost or stepped immediately.");
            launcher.ProjectileHit -= relaunch;
            launcher.ClearAll();
            Pass();

            // 콜백에서 자기 구독 해제.
            int selfEvents = 0;
            Action<Vector2> once = null;
            once = _ => { selfEvents++; launcher.ProjectileHit -= once; };
            launcher.ProjectileHit += once;
            Check(launcher.Launch(Origin, Vector2.up, new DamageInfo(7f))
                  && launcher.Launch(Origin, Vector2.down, new DamageInfo(7f)), "Launch failed.");
            launcher.Step(2f);
            Check(launcher.ActiveCount == 0 && selfEvents == 1, "Self-unsubscribing callback broke Step.");
            Pass();
        }
        finally
        {
            launcher.ProjectileHit -= clearAll;
            DestroyAll(objects, launcher);
        }
    }

    private static void CheckDirectionalSprites(BodyDefinition body)
    {
        var sheet = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .OrderBy(sprite => int.Parse(sprite.name.Substring(sprite.name.LastIndexOf('_') + 1))).ToArray();
        Check(sheet.Length == 32, "mage_projectile_8dir.png is not sliced into 32 sprites (4 columns x 8 rows).");
        Pass();

        var fallback = sheet[0];
        var objects = new List<GameObject>();
        CreatePlayer(body, true, objects, out _, out _, out var launcher);
        SetField(launcher, "directionalSprites", sheet);
        SetField(launcher, "projectileSprite", fallback);
        float frameRate = GetField<float>(launcher, "frameRate");
        try
        {
            Check(launcher.Launch(Origin, Vector2.down, new DamageInfo(7f)), "Launch failed.");
            var renderer = GetField<Transform>(launcher, "poolRoot").GetChild(0).GetComponent<SpriteRenderer>();
            Check(renderer.sprite == sheet[0], "Downward launch did not use row S frame 0.");
            Check(renderer.transform.localScale.x > 0f && Mathf.Approximately(renderer.transform.localScale.x, renderer.transform.localScale.y),
                "Sheet scale is invalid.");

            // 프레임은 4칸을 순환한다(0.5/frameRate초 → 같은 프레임, 1.5/frameRate초 → 다음 프레임).
            launcher.Step(Step);
            Check(renderer.sprite == sheet[0], "Frame changed before one frame period.");
            launcher.Step(1.2f / frameRate);
            Check(renderer.sprite == sheet[1], "Frame did not advance to column 1.");
            launcher.Step(3f / frameRate);
            Check(renderer.sprite == sheet[0] || renderer.sprite == sheet[1] || renderer.sprite == sheet[2] || renderer.sprite == sheet[3],
                "Frame left row S while the direction was unchanged.");
            Pass();

            // 풀에서 재사용하면 새 방향·프레임 0부터 시작한다.
            launcher.ClearAll();
            Check(launcher.Launch(Origin, Vector2.right, new DamageInfo(7f)) && launcher.CreatedCount == 1,
                "Pool did not reuse the projectile object.");
            Check(renderer.sprite == sheet[6 * 4], "Reused projectile did not reset to row E frame 0.");
            launcher.ClearAll();
            Check(launcher.Launch(Origin, FromAngle(135f), new DamageInfo(7f)) && renderer.sprite == sheet[3 * 4],
                "Reused projectile did not switch to row NW.");
            Pass();

            // 시트를 비우면 지금처럼 projectileSprite 한 장으로 동작한다.
            launcher.ClearAll();
            DestroyAll(new List<GameObject>(), launcher);
            SetField(launcher, "poolRoot", null);
            SetField(launcher, "directionalSprites", null);
            Check(launcher.Launch(Origin, Vector2.up, new DamageInfo(7f)), "Launch failed.");
            var single = GetField<Transform>(launcher, "poolRoot").GetChild(0).GetComponent<SpriteRenderer>();
            Check(single.sprite == fallback, "Single-sprite fallback did not use projectileSprite.");
            launcher.Step(0.5f);
            Check(single.sprite == fallback, "Single-sprite projectile changed sprite.");
            Pass();
        }
        finally
        {
            DestroyAll(objects, launcher);
        }
    }

    private static void CreatePlayer(
        BodyDefinition body,
        bool enterBody,
        List<GameObject> objects,
        out PlayerStateController state,
        out PlayerAutoAttackController attack,
        out PlayerProjectileLauncher launcher)
    {
        var player = new GameObject("Mage projectile check player");
        objects.Add(player);
        player.SetActive(false);
        player.transform.position = Origin;
        player.AddComponent<Rigidbody2D>();
        player.AddComponent<CircleCollider2D>().radius = 0.3f;
        var movement = player.AddComponent<PlayerMovement>();
        state = player.AddComponent<PlayerStateController>();
        attack = player.AddComponent<PlayerAutoAttackController>();
        launcher = player.AddComponent<PlayerProjectileLauncher>();
        SetField(launcher, "mapBoundsSearched", true);
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        Invoke(attack, "Awake");
        Invoke(attack, "OnEnable");
        if (enterBody)
        {
            Check(state.EnterBody(body), "Failed to enter mage body.");
        }
    }

    private static EnemyLifecycle2D CreateEnemy(
        EnemyDefinition definition,
        Vector2 position,
        List<GameObject> objects)
    {
        var enemy = new GameObject("Mage projectile check enemy");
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
        data.FindProperty("id").stringValue = "mage.check";
        data.FindProperty("displayName").stringValue = "Mage Check";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 2f;
        data.FindProperty("basicAttackKind").intValue = (int)BodyBasicAttackKind.RandomProjectile;
        data.FindProperty("attackDamage").floatValue = 7f;
        data.FindProperty("attackSpeed").floatValue = 13f;
        data.FindProperty("attackIntervalBase").floatValue = 10f;
        data.FindProperty("attackRange").floatValue = 5f;
        data.ApplyModifiedPropertiesWithoutUndo();
        Check(definition.BasicAttackKind == BodyBasicAttackKind.RandomProjectile, "Check body kind not applied.");
        return definition;
    }

    private static EnemyDefinition CreateEnemyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "enemy.projectile-check";
        data.FindProperty("displayName").stringValue = "Projectile Check";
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

    private static void StepFor(PlayerProjectileLauncher launcher, float seconds)
    {
        for (float t = 0f; t < seconds - 0.0001f; t += Step)
        {
            launcher.Step(Step);
            Physics2D.SyncTransforms();
        }
    }

    private static void StepUntil(PlayerProjectileLauncher launcher, Func<bool> done, float maxSeconds)
    {
        for (float t = 0f; t < maxSeconds && !done(); t += Step)
        {
            launcher.Step(Step);
            Physics2D.SyncTransforms();
        }

        Check(done(), "Projectile did not resolve in time.");
    }

    private static void DestroyAll(List<GameObject> objects, PlayerProjectileLauncher launcher)
    {
        if (launcher != null)
        {
            var root = GetField<Transform>(launcher, "poolRoot");
            if (root != null) UnityEngine.Object.DestroyImmediate(root.gameObject);
        }

        for (int i = objects.Count - 1; i >= 0; i--)
        {
            if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
        }

        Physics2D.SyncTransforms();
    }

    private static void Pass() => passed++;

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, Private)?.Invoke(target, null);
    }

    private static void SetField(object target, string name, object value)
    {
        var field = target.GetType().GetField(name, Private);
        Check(field != null, $"Field {name} not found.");
        field.SetValue(target, value);
    }

    private static T GetField<T>(object target, string name)
    {
        return (T)target.GetType().GetField(name, Private).GetValue(target);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
