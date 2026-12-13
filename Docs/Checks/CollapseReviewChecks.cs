using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Core;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CollapseReviewChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Call(object target, string name)
        => target.GetType().GetMethod(name, Private)?.Invoke(target, null);
    private static void Set(object target, string name, object value)
        => target.GetType().GetField(name, Private).SetValue(target, value);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Editor-side regression checks: invoke lifecycle/tick methods explicitly.
    // Does not enter Play mode or alter the user's open Scene contents.
    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Requires Edit mode.");
        Check(GameFlow.Instance == null, "Unexpected active GameFlow; leave user state alone.");
        Check(Time.deltaTime > 0f, "Need nonzero deltaTime to check countdown.");
        var original = SceneManager.GetActiveScene();
        var originalDirty = original.isDirty;
        var preview = EditorSceneManager.NewPreviewScene();
        var previousScale = Time.timeScale;
        var passed = new List<string>();
        var body = ScriptableObject.CreateInstance<BodyDefinition>();
        GameObject owner = null;
        GameObject flowOwner = null;
        CollapseSystem collapse = null;
        try
        {
            Time.timeScale = 1f;
            owner = new GameObject("CollapseReviewChecks");
            owner.SetActive(false);
            SceneManager.MoveGameObjectToScene(owner, preview);
            var player = owner.AddComponent<PlayerStateController>();
            collapse = owner.AddComponent<CollapseSystem>();
            Call(owner.GetComponent<PlayerMovement>(), "Awake");
            owner.GetComponent<PlayerMovement>().enabled = false;
            Call(player, "Awake");
            Call(collapse, "Awake");
            Check(collapse.Value == 0f, "Initial soul collapse must be zero.");
            player.EnterBody(body);
            Check(collapse.Value == 100f && collapse.Max == 100f && collapse.Normalized == 1f,
                "Fresh body must start at 100.");
            passed.Add("initial soul / body entry");

            Set(collapse, "value", 20f);
            int changes = 0;
            collapse.Changed += (_, __) => changes++;
            collapse.enabled = false;
            Call(collapse, "OnDisable");
            collapse.enabled = true;
            Call(collapse, "OnEnable");
            owner.SetActive(true);
            owner.SetActive(false);
            owner.SetActive(true);
            Check(collapse.Value == 20f && changes == 0, "Reactivation refilled collapse.");
            passed.Add("component and GameObject reactivation preserves 20");

            Call(collapse, "LateUpdate");
            Check(collapse.Value < 20f && changes == 1, "Countdown did not resume.");
            passed.Add("countdown resumes");

            collapse.enabled = false;
            player.EnterBody(body);
            Check(collapse.Value == 100f, "Body change while disabled was missed.");
            player.ResetForNewRun();
            Check(collapse.Value == 0f, "Soul reset while disabled was missed.");
            player.EnterBody(body);
            collapse.enabled = true;
            Check(collapse.Value == 100f, "Disabled transition synchronization failed.");
            passed.Add("disabled body changes and restart stay synchronized");

            Set(collapse, "value", 20f);
            var beforeDamage = collapse.Value;
            player.TakeDamage(1f);
            Check(collapse.Value == beforeDamage, "Damage changed collapse.");
            player.TakeDamage(body.MaxHp);
            Check(player.IsGameOverRequested && player.Form == PlayerForm.Body, "HP zero lost priority.");
            changes = 0;
            for (int i = 0; i < 3; i++) Call(collapse, "LateUpdate");
            Check(collapse.Value == 20f && changes == 0, "Countdown/notifications continued after death.");
            Check(!player.LeaveBody(BodyLeaveReason.Voluntary), "Dead body could be left.");
            passed.Add("damage independence / HP zero freezes collapse without GameFlow");

            player.ResetForNewRun();
            player.EnterBody(body);
            int dissolved = 0;
            BodyDefinition oldBody = null;
            BodyLeaveReason? reason = null;
            bool soulAtEvent = false;
            player.BodyDissolved += (lost, why) =>
            {
                dissolved++;
                oldBody = lost;
                reason = why;
                soulAtEvent = player.Form == PlayerForm.Soul && player.CurrentBody == null;
            };
            Time.timeScale = 0f;
            Set(collapse, "value", 20f);
            changes = 0;
            Check(!player.LeaveBody(BodyLeaveReason.Voluntary), "Voluntary exit bypassed timeScale pause.");
            Check(!player.LeaveBody(BodyLeaveReason.Collapse), "Collapse exit bypassed timeScale pause.");
            Call(collapse, "LateUpdate");
            Check(collapse.Value == 20f && dissolved == 0 && changes == 0, "Pause mutated state.");
            Time.timeScale = 1f;
            passed.Add("pause blocks countdown and both exit reasons");

            Check(player.LeaveBody(BodyLeaveReason.Voluntary), "Voluntary exit rejected.");
            Check(dissolved == 1 && oldBody == body && reason == BodyLeaveReason.Voluntary && soulAtEvent,
                "Dissolved event lost body, reason, or committed state.");
            Check(!player.LeaveBody(BodyLeaveReason.Voluntary) && dissolved == 1, "Duplicate exit notified twice.");
            passed.Add("typed event retains body after soul transition / duplicate exit rejected");

            player.EnterBody(body);
            Set(collapse, "value", 0.001f);
            Call(collapse, "LateUpdate");
            Call(collapse, "LateUpdate");
            Check(dissolved == 2 && reason == BodyLeaveReason.Collapse && collapse.Value == 0f,
                "Collapse zero must notify exactly once.");
            passed.Add("collapse zero converts once");

            player.ResetForNewRun();
            player.EnterBody(body);
            player.EnterBody(body);
            Check(dissolved == 2 && collapse.Value == 100f, "Direct body switch notified dissolution.");
            player.ResetForNewRun();
            Check(dissolved == 2 && !player.IsGameOverRequested, "Restart notified dissolution or kept death latch.");
            passed.Add("direct body switch / restart do not dissolve");

            player.EnterBody(body);
            Set(collapse, "value", 0.001f);
            player.TakeDamage(body.MaxHp); // the default-order LateUpdate damage producer's action
            Call(collapse, "LateUpdate");
            Check(player.IsGameOverRequested && player.Form == PlayerForm.Body && dissolved == 2,
                "Lethal damage before collapse tick failed priority.");
            var order = typeof(CollapseSystem).GetCustomAttribute<DefaultExecutionOrder>();
            Check(order != null && order.order == 10000, "LateUpdate execution order contract missing.");
            var script = MonoScript.FromMonoBehaviour(collapse);
            var importerOrder = MonoImporter.GetExecutionOrder(script);
            Check(importerOrder == 0 || importerOrder == order.order, "Custom execution order overrides the contract.");
            passed.Add("lethal damage beats pending collapse / default execution order 10000 with no conflicting override");

            Check(new SerializedObject(collapse).FindProperty("maxCollapse") == null,
                "Maximum must not remain Inspector-editable.");
            passed.Add("fixed maximum / serialized duration");

            flowOwner = new GameObject("CollapseReviewFlow");
            flowOwner.SetActive(false);
            SceneManager.MoveGameObjectToScene(flowOwner, preview);
            var flow = flowOwner.AddComponent<GameFlow>();
            Call(flow, "Awake");
            player.ResetForNewRun();
            player.EnterBody(body);
            Check(!player.LeaveBody(BodyLeaveReason.Voluntary), "Start state allowed body exit.");
            Check(flow.StartGame() && flow.Pause(), "GameFlow pause setup failed.");
            Check(!player.LeaveBody(BodyLeaveReason.Voluntary), "GameFlow pause allowed body exit.");
            Check(flow.Resume() && player.LeaveBody(BodyLeaveReason.Voluntary), "Resume failed to allow exit.");
            passed.Add("GameFlow non-PLAY / pause / resume guards");

            return "PASS " + passed.Count + " checks:\n" + string.Join("\n", passed);
        }
        finally
        {
            if (collapse != null) Call(collapse, "OnDestroy");
            if (flowOwner != null) Call(flowOwner.GetComponent<GameFlow>(), "OnDestroy");
            EditorSceneManager.ClosePreviewScene(preview);
            UnityEngine.Object.DestroyImmediate(body);
            Time.timeScale = previousScale;
            SceneManager.SetActiveScene(original);
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }
}
