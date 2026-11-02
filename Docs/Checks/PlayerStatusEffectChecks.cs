using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PlayerStatusEffectChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Vector2 Origin = new Vector2(16000f, 16000f);

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run status effect checks.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = CreateBodyDefinition();

        try
        {
            CheckStun(body);
            CheckSlow(body);
            CheckKnockback(body);
            CheckSoulIsImmune();
            CheckInvincibleIsImmune(body);
            CheckClearedOnFormChange(body);
            CheckPauseFreezesDuration(body);
            CheckInvalidArguments(body);
            return "Player status effects: 35 checks PASS";
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.DestroyImmediate(body);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static void CheckStun(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out _, out var movement, out var effects, out var rb);
        try
        {
            SetField(movement, "moveInput", Vector2.right);
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(3f, 0f)), "Free movement did not use the body speed.");

            Check(effects.ApplyStun(1f) && effects.IsStunned, "Body could not be stunned.");
            Fixed(movement);
            Check(movement.DesiredVelocity == Vector2.zero, "Stunned body kept moving.");

            Check(effects.ApplyStun(0.5f), "A shorter stun was refused.");
            Tick(effects, 0.6f);
            Check(effects.IsStunned, "A shorter stun shortened the longer one.");

            Tick(effects, 0.5f);
            Check(!effects.IsStunned, "Stun did not end after its duration.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(3f, 0f)), "Movement did not resume after stun.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckSlow(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out _, out var movement, out var effects, out var rb);
        try
        {
            SetField(movement, "moveInput", Vector2.right);
            Check(effects.ApplySlow(0.7f, 2f) && effects.IsSlowed, "Body could not be slowed.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(2.1f, 0f)), "30% slow did not reduce speed to 2.1.");

            Check(effects.ApplySlow(0.5f, 1f), "A stronger slow was refused.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(1.5f, 0f)), "Stronger slow did not win.");

            Check(effects.ApplySlow(0.9f, 0.5f), "A weaker slow was refused.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(1.5f, 0f)), "Slows were multiplied or the weaker one replaced the stronger one.");

            Tick(effects, 1.5f);
            Check(effects.IsSlowed, "Slow ended before the longest duration.");
            Tick(effects, 0.6f);
            Check(!effects.IsSlowed && effects.SlowMultiplier == 1f, "Slow did not end.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(3f, 0f)), "Speed did not return after slow.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckKnockback(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out _, out var movement, out var effects, out var rb);
        try
        {
            Check(effects.ApplyKnockback(Vector2.left, 1f, 0.2f) && effects.IsKnockedBack, "Body could not be knocked back.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(-5f, 0f)), "Knockback speed was not distance / seconds.");

            SetField(movement, "moveInput", Vector2.up);
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(-5f, 3f)), "Input movement was lost during knockback.");

            Tick(effects, 0.25f);
            Check(!effects.IsKnockedBack, "Knockback did not end after its duration.");
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(0f, 3f)), "Knockback velocity stayed after it ended.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckSoulIsImmune()
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, false, null, out var state, out var movement, out var effects, out var rb);
        try
        {
            Check(state.Form == PlayerForm.Soul, "Check player did not start as soul.");
            Check(!effects.ApplyStun(1f) && !effects.ApplySlow(0.5f, 1f) && !effects.ApplyKnockback(Vector2.right, 1f),
                "Soul received a status effect.");
            Check(!effects.IsStunned && !effects.IsSlowed && !effects.IsKnockedBack, "Soul has a status effect flag set.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckInvincibleIsImmune(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out var state, out _, out var effects, out _);
        try
        {
            state.GrantInvincibility(1f);
            Check(!effects.ApplyStun(1f) && !effects.IsStunned, "Invincible body (possession effect) was stunned.");

            state.ClearInvincibility();
            Check(effects.ApplyStun(1f), "Body could not be stunned after invincibility ended.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckClearedOnFormChange(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out var state, out var movement, out var effects, out var rb);
        try
        {
            effects.ApplyStun(5f);
            effects.ApplySlow(0.5f, 5f);
            Check(state.LeaveBody(BodyLeaveReason.Voluntary), "Failed to leave the body.");
            Check(!effects.IsStunned && !effects.IsSlowed, "Status effects stayed after turning into a soul.");

            Check(state.EnterBody(body), "Failed to enter the body again.");
            SetField(movement, "moveInput", Vector2.right);
            Fixed(movement);
            Check(Approx(movement.DesiredVelocity, new Vector2(3f, 0f)), "The new body inherited the old body's status effects.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckPauseFreezesDuration(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out _, out _, out var effects, out _);
        try
        {
            effects.ApplyStun(1f);
            Time.timeScale = 0f;
            Invoke(effects, "Update");
            Check(effects.IsStunned && (float)GetField(effects, "stunRemaining") == 1f,
                "Paused game advanced the stun timer.");
        }
        finally
        {
            Time.timeScale = 1f;
            DestroyAll(objects);
        }
    }

    private static void CheckInvalidArguments(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        CreatePlayer(objects, true, body, out _, out _, out var effects, out _);
        try
        {
            Check(!effects.ApplyStun(0f) && !effects.ApplyStun(-1f), "Non-positive stun duration was accepted.");
            Check(!effects.ApplySlow(0f, 1f) && !effects.ApplySlow(1.5f, 1f) && !effects.ApplySlow(0.5f, 0f),
                "Invalid slow arguments were accepted.");
            Check(!effects.ApplyKnockback(Vector2.zero, 1f) && !effects.ApplyKnockback(Vector2.right, 0f)
                  && !effects.ApplyKnockback(Vector2.right, 1f, 0f), "Invalid knockback arguments were accepted.");
            Check(!effects.IsStunned && !effects.IsSlowed && !effects.IsKnockedBack, "Invalid arguments changed the state.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CreatePlayer(
        List<GameObject> objects,
        bool enterBody,
        BodyDefinition body,
        out PlayerStateController state,
        out PlayerMovement movement,
        out PlayerStatusEffects effects,
        out Rigidbody2D rb)
    {
        var player = new GameObject("Status effect check player");
        objects.Add(player);
        player.SetActive(false);
        player.transform.position = Origin;
        rb = player.AddComponent<Rigidbody2D>();
        movement = player.AddComponent<PlayerMovement>();
        state = player.AddComponent<PlayerStateController>();
        effects = player.AddComponent<PlayerStatusEffects>();
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        Invoke(effects, "Awake");
        Invoke(effects, "OnEnable");
        if (enterBody) Check(state.EnterBody(body), "Failed to enter the check body.");
    }

    private static BodyDefinition CreateBodyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<BodyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "status.effect.check";
        data.FindProperty("displayName").stringValue = "Status Effect Check";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 3f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static void Fixed(PlayerMovement movement) { }

    private static void Tick(PlayerStatusEffects effects, float seconds)
    {
        effects.GetType().GetMethod("Tick", Private).Invoke(effects, new object[] { seconds });
    }

    private static bool Approx(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 0.0001f;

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
