using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 플레이어 HP 회복(Heal)과 물약 수신기(PlayerPotionReceiver) 점검.
/// 실행: -executeMethod PlayerHealChecks.Main (Unity 에디터가 열려 있으면 복사한 프로젝트로 batch 실행)
/// </summary>
public static class PlayerHealChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Vector2 Origin = new Vector2(17000f, 17000f);

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        Check(Time.timeScale > 0f, "A paused Editor cannot run heal checks.");

        var original = SceneManager.GetActiveScene();
        // 저장된 Scene이 없는(제목 없는) 상태에서는 Additive로 새 Scene을 만들 수 없으므로, 그때는 Single로 연다.
        bool hasUserScene = !string.IsNullOrEmpty(original.path);
        bool originalDirty = hasUserScene && original.isDirty;
        var temporary = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene, hasUserScene ? NewSceneMode.Additive : NewSceneMode.Single);
        var body = CreateBodyDefinition();

        try
        {
            CheckHealCapsAtMax(body);
            CheckHealRefusals(body);
            CheckSoulCannotHeal(body);
            CheckPausedCannotHeal(body);
            CheckReceiver(body);
            CheckReceiverKeepsAcceptedPotionWhenListenerThrows(body);
            return "Player heal: PASS";
        }
        finally
        {
            Time.timeScale = 1f;
            UnityEngine.Object.DestroyImmediate(body);
            if (hasUserScene)
            {
                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(temporary, true);
                Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
            }
        }
    }

    private static void CheckHealCapsAtMax(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, body, false);
        try
        {
            var events = 0;
            player.HpChanged += (_, _) => events++;

            Check(player.TakeDamage(30f) && player.CurrentHp == 70f, "Setup damage failed.");
            events = 0;

            Check(player.Heal(20f) && player.CurrentHp == 90f, "Heal did not add the amount.");
            Check(events == 1, "Heal did not raise HpChanged once.");

            Check(player.Heal(50f) && player.CurrentHp == 100f, "Heal exceeded or missed the max HP.");
            Check(events == 2, "Capped heal did not raise HpChanged once.");

            Check(!player.Heal(1f) && player.CurrentHp == 100f, "Heal at max HP was accepted.");
            Check(events == 2, "Refused heal raised HpChanged.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckHealRefusals(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, body, false);
        try
        {
            player.TakeDamage(30f);
            foreach (var bad in new[] { 0f, -5f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Check(!player.Heal(bad) && player.CurrentHp == 70f, "Invalid heal amount " + bad + " changed HP.");
            }
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckSoulCannotHeal(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, null, false);
        try
        {
            Check(player.Form == PlayerForm.Soul, "Check player did not start as a soul.");
            Check(!player.Heal(10f) && player.CurrentHp == 0f, "Soul healed.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckPausedCannotHeal(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, body, false);
        try
        {
            player.TakeDamage(30f);
            Time.timeScale = 0f;
            Check(!player.Heal(10f) && player.CurrentHp == 70f, "Paused game healed.");
            Time.timeScale = 1f;
            Check(player.Heal(10f) && player.CurrentHp == 80f, "Heal did not resume after pause.");
        }
        finally
        {
            Time.timeScale = 1f;
            DestroyAll(objects);
        }
    }

    private static void CheckReceiver(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, body, true);
        var receiver = player.GetComponent<PlayerPotionReceiver>();
        try
        {
            Check(!receiver.TryReceivePotion(5) && player.CurrentHp == 100f, "Potion was consumed at max HP.");

            player.TakeDamage(30f);
            Check(receiver.TryReceivePotion(5) && player.CurrentHp == 75f, "Potion did not heal 5 HP.");
            Check(receiver.TryReceivePotion(500) && player.CurrentHp == 100f, "Large potion exceeded the max HP.");
            Check(!receiver.TryReceivePotion(5), "Potion was consumed again at max HP.");

            player.TakeDamage(10f);
            Check(!receiver.TryReceivePotion(0) && !receiver.TryReceivePotion(-3) && player.CurrentHp == 90f,
                "Non-positive potion changed HP.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static void CheckReceiverKeepsAcceptedPotionWhenListenerThrows(BodyDefinition body)
    {
        var objects = new List<GameObject>();
        var player = CreatePlayer(objects, body, true);
        var receiver = player.GetComponent<PlayerPotionReceiver>();
        try
        {
            player.TakeDamage(30f);
            player.HpChanged += (_, _) => throw new InvalidOperationException("listener failure (expected in this check)");
            Check(receiver.TryReceivePotion(5), "Potion was reported as rejected after HP was already committed.");
            Check(player.CurrentHp == 75f, "HP was not committed when a listener threw.");
        }
        finally
        {
            DestroyAll(objects);
        }
    }

    private static PlayerStateController CreatePlayer(List<GameObject> objects, BodyDefinition body, bool withReceiver)
    {
        var go = new GameObject("Heal check player");
        objects.Add(go);
        go.SetActive(false);
        go.transform.position = Origin;
        go.AddComponent<Rigidbody2D>();
        var movement = go.AddComponent<PlayerMovement>();
        var state = go.AddComponent<PlayerStateController>();
        PlayerPotionReceiver receiver = withReceiver ? go.AddComponent<PlayerPotionReceiver>() : null;
        Invoke(movement, "Awake");
        Invoke(state, "Awake");
        if (receiver != null) Invoke(receiver, "Awake");
        if (body != null) Check(state.EnterBody(body), "Failed to enter the check body.");
        return state;
    }

    private static BodyDefinition CreateBodyDefinition()
    {
        var definition = ScriptableObject.CreateInstance<BodyDefinition>();
        var data = new SerializedObject(definition);
        data.FindProperty("id").stringValue = "heal.check";
        data.FindProperty("displayName").stringValue = "Heal Check";
        data.FindProperty("maxHp").floatValue = 100f;
        data.FindProperty("moveSpeed").floatValue = 3f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return definition;
    }

    private static void Invoke(object target, string method)
    {
        target.GetType().GetMethod(method, Private)?.Invoke(target, null);
    }

    private static void DestroyAll(List<GameObject> objects)
    {
        for (int i = objects.Count - 1; i >= 0; i--)
        {
            if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
