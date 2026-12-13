using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SoulShift.Core;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// PR #108 리뷰(P2): 공격 연출이 게임 종료·타이틀 전환·새 런·비활성화·파괴에서 공격 자세(외형 덮어쓰기)와
/// 생성한 이펙트를 정리하는지 실제 Player 프리팹으로 확인한다. 편집 모드에는 코루틴이 돌지 않으므로
/// 코루틴 함수를 직접 한 번 진행시켜 이펙트가 생긴 상태를 만든다.
/// </summary>
public static class PlayerAttackEffectCleanupChecks
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Vector2 Origin = new Vector2(18000f, 18000f);
    private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
    private const string KnightPath = "Assets/_Project/Data/Enemies/Body_Warrior.asset";

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");

        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temporary);

        try
        {
            foreach (var next in new[] { GameState.GameOver, GameState.Clear, GameState.Start })
            {
                CheckSoulCleanup($"game state {next}", p => Call(p.soul, "OnGameStateChanged", GameState.Play, next));
                CheckBodyCleanup($"game state {next}", p => Call(p.body, "OnGameStateChanged", GameState.Play, next));
            }

            CheckSoulCleanup("new run", p => Call(p.soul, "StopEffects"));
            CheckBodyCleanup("new run", p => Call(p.body, "StopEffects"));
            CheckSoulCleanup("OnDisable", p => Call(p.soul, "OnDisable"));
            CheckBodyCleanup("OnDisable", p => Call(p.body, "OnDisable"));
            CheckSoulCleanup("owner destroy", p =>
            {
                Call(p.soul, "OnDisable");
                Call(p.soul, "OnDestroy");
                UnityEngine.Object.DestroyImmediate(p.player);
            });
            CheckBodyCleanup("owner destroy", p =>
            {
                Call(p.body, "OnDisable");
                Call(p.body, "OnDestroy");
                UnityEngine.Object.DestroyImmediate(p.player);
            });
            CheckPauseKeepsEffects();
            return $"Player attack effect cleanup: {checks} checks PASS";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private sealed class Setup
    {
        public GameObject player;
        public SoulAttackEffect soul;
        public BodyAttackEffect body;
        public PlayerSpriteAnimator animator;
        public PlayerStateController state;
    }

    private static void CheckSoulCleanup(string situation, Action<Setup> trigger)
    {
        var p = CreatePlayer();
        try
        {
            StartSoulEffects(p);
            Check(CountFx("SoulAttackFx") == 1, $"[{situation}] soul FX was not created for the check.");
            Check(p.animator.IsVisualOverridden, $"[{situation}] soul pose did not take over the sprite for the check.");

            trigger(p);

            Check(CountFx("SoulAttackFx") == 0, $"[{situation}] soul FX stayed in the scene.");
            if (p.player != null)
                Check(!p.animator.IsVisualOverridden, $"[{situation}] soul pose override stayed.");
        }
        finally
        {
            if (p.player != null) UnityEngine.Object.DestroyImmediate(p.player);
            ClearFx();
        }
    }

    private static void CheckBodyCleanup(string situation, Action<Setup> trigger)
    {
        var p = CreatePlayer();
        try
        {
            StartBodyEffects(p);
            Check(CountFx("BodyAttackFx") == 1, $"[{situation}] body FX was not created for the check.");
            Check(p.animator.IsVisualOverridden, $"[{situation}] body pose did not take over the sprite for the check.");

            trigger(p);

            Check(CountFx("BodyAttackFx") == 0, $"[{situation}] body FX stayed in the scene.");
            if (p.player != null)
                Check(!p.animator.IsVisualOverridden, $"[{situation}] body pose override stayed.");
        }
        finally
        {
            if (p.player != null) UnityEngine.Object.DestroyImmediate(p.player);
            ClearFx();
        }
    }

    // 일시정지는 새 런이 아니므로 재개하면 이어서 재생해야 한다. 정리하지 않는다.
    private static void CheckPauseKeepsEffects()
    {
        var p = CreatePlayer();
        try
        {
            StartSoulEffects(p);
            StartBodyEffects(p);
            Call(p.soul, "OnGameStateChanged", GameState.Play, GameState.Pause);
            Call(p.body, "OnGameStateChanged", GameState.Play, GameState.Pause);
            Check(CountFx("SoulAttackFx") == 1 && CountFx("BodyAttackFx") == 1, "Pause removed the attack FX.");
        }
        finally
        {
            if (p.player != null) UnityEngine.Object.DestroyImmediate(p.player);
            ClearFx();
        }
    }

    private static void StartSoulEffects(Setup p)
    {
        var frames = (Sprite[])GetField(p.soul, "castFrames");
        Check(frames != null && frames.Length > 0, "Player prefab SoulAttackEffect has no cast frames.");
        var fx = (IEnumerator)Call(p.soul, "PlayFx", frames, 0, frames.Length, Origin, true);
        fx.MoveNext();

        var pose = (IEnumerator)Call(p.soul, "PlayPose", 0);
        pose.MoveNext();
    }

    private static void StartBodyEffects(Setup p)
    {
        var knight = AssetDatabase.LoadAssetAtPath<BodyDefinition>(KnightPath);
        Check(knight != null && p.state.EnterBody(knight), "Failed to enter the knight body.");

        var visuals = (Array)GetField(p.body, "visuals");
        object visual = visuals.Cast<object>().First(v => (string)v.GetType().GetField("bodyId").GetValue(v) == "knight");
        var fx = (IEnumerator)Call(p.body, "PlayFx", visual, 0, Vector2.right);
        fx.MoveNext();

        var pose = (IEnumerator)Call(p.body, "PlayPose", visual, "knight", 0);
        pose.MoveNext();
    }

    private static Setup CreatePlayer()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Check(prefab != null, "Player prefab is missing.");
        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        player.transform.position = Origin;

        var behaviours = player.GetComponents<MonoBehaviour>();
        foreach (var mb in behaviours) Call(mb, "Awake");
        foreach (var mb in behaviours) Call(mb, "OnEnable");

        var setup = new Setup
        {
            player = player,
            soul = player.GetComponent<SoulAttackEffect>(),
            body = player.GetComponent<BodyAttackEffect>(),
            animator = player.GetComponent<PlayerSpriteAnimator>(),
            state = player.GetComponent<PlayerStateController>()
        };
        Check(setup.soul != null && setup.body != null, "Player prefab lacks an attack effect component.");
        return setup;
    }

    private static int CountFx(string name)
    {
        return SceneManager.GetActiveScene().GetRootGameObjects().Count(go => go != null && go.name == name);
    }

    private static void ClearFx()
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go != null && (go.name == "SoulAttackFx" || go.name == "BodyAttackFx" || go.name == "SoulAttackShot"))
                UnityEngine.Object.DestroyImmediate(go);
        }
    }

    private static object Call(object target, string method, params object[] args)
    {
        var info = target.GetType().GetMethod(method, Instance);
        if (info == null) return null;
        return info.Invoke(target, args.Length == 0 ? null : args);
    }

    private static object GetField(object target, string name)
    {
        return target.GetType().GetField(name, Instance)?.GetValue(target);
    }

    private static int checks;

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }
}
