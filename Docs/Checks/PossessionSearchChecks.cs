using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PossessionSearchChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    // Editor physics-query regression checks; no Play mode or Scene save.
    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var body = ScriptableObject.CreateInstance<BodyDefinition>();
        var objects = new List<GameObject>();
        var passed = new List<string>();
        var origin = new Vector2(10000f, 10000f);
        try
        {
            var owner = new GameObject("Possession search checks");
            owner.SetActive(false);
            owner.transform.position = origin;
            var possession = owner.AddComponent<PossessionSystem>();
            typeof(PossessionSystem).GetMethod("Awake", Private).Invoke(possession, null);

            Physics2D.SyncTransforms();
            Check(possession.FindNearestCorpse() == null, "Empty query returned a corpse.");
            passed.Add("empty query");

            var outside = CreateCorpse("Outside", origin + Vector2.right * 2.4f, body, objects);
            Physics2D.SyncTransforms();
            Check(possession.FindNearestCorpse() == null, "Selected center at 2.4 with range 2.");
            passed.Add("overlapping collider with out-of-range center rejected");

            outside.transform.position = origin + Vector2.right * 2f;
            Physics2D.SyncTransforms();
            Check(ReferenceEquals(possession.FindNearestCorpse(), outside), "Exact range boundary rejected.");
            passed.Add("center exactly at range 2 accepted");

            var inside = CreateCorpse("Inside", origin + Vector2.right * 1.5f, body, objects);
            var invalid = CreateCorpse("Invalid closest", origin + Vector2.right * 0.25f, null, objects);
            Physics2D.SyncTransforms();
            Check(ReferenceEquals(possession.FindNearestCorpse(), inside), "Nearest valid selection failed.");
            passed.Add("nearest valid corpse / invalid closer corpse skipped");

            typeof(PossessionSystem).GetField("corpseLayers", Private).SetValue(possession, (LayerMask)(1 << 8));
            Check(possession.FindNearestCorpse() == null, "Ignored corpse layer filter.");
            typeof(PossessionSystem).GetField("corpseLayers", Private).SetValue(possession, (LayerMask)(~0));
            passed.Add("layer mask respected");
            foreach (var go in objects) UnityEngine.Object.DestroyImmediate(go);
            objects.Clear();

            var colliders = new List<Collider2D>();
            for (int i = 0; i < 64; i++)
            {
                var go = new GameObject("Dense non-corpse " + i);
                objects.Add(go);
                go.transform.position = origin + new Vector2((i % 8 - 3.5f) * 0.1f, (i / 8 - 3.5f) * 0.1f);
                var collider = go.AddComponent<CircleCollider2D>();
                collider.radius = 0.02f;
                collider.isTrigger = true;
                colliders.Add(collider);
            }
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = ~0 };
            var limited = new Collider2D[32];
            Check(Physics2D.OverlapCircle(origin, 2f, filter, limited) == 32, "Density setup failed.");
            var excluded = colliders.First(c => !limited.Contains(c));
            var omittedCorpse = excluded.gameObject.AddComponent<PlayerTestCorpse>();
            InitializeCorpse(omittedCorpse, body);
            Check(ReferenceEquals(possession.FindNearestCorpse(), omittedCorpse), "Valid corpse beyond first 32 omitted.");
            passed.Add("64 colliders: finds valid corpse omitted by original 32-slot query");
            foreach (var go in objects) UnityEngine.Object.DestroyImmediate(go);
            objects.Clear();

            PlayerTestCorpse nearest = null;
            for (int i = 0; i < 64; i++)
            {
                float distance = i == 63 ? 0.1f : 1f + i * 0.01f;
                var c = CreateCorpse("Dense corpse " + i, origin + Vector2.right * distance, body, objects);
                if (i == 63) nearest = c;
            }
            Physics2D.SyncTransforms();
            Check(ReferenceEquals(possession.FindNearestCorpse(), nearest), "Nearest of 64 valid corpses not selected.");
            passed.Add("nearest selection across 64 valid corpses");
            foreach (var go in objects) UnityEngine.Object.DestroyImmediate(go);
            objects.Clear();
            Physics2D.SyncTransforms();
            Check(possession.FindNearestCorpse() == null, "Reused result collection retained stale entries.");
            passed.Add("grown result collection clears stale entries on next query");

            return "Possession search: " + passed.Count + " checks PASS\n" + string.Join("\n", passed);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
            UnityEngine.Object.DestroyImmediate(body);
            Physics2D.SyncTransforms();
            Check(original.isDirty == originalDirty, "User Scene dirty state changed.");
        }
    }

    private static PlayerTestCorpse CreateCorpse(string name, Vector2 position, BodyDefinition body, List<GameObject> objects)
    {
        var go = new GameObject(name);
        objects.Add(go);
        go.transform.position = position;
        var collider = go.AddComponent<CircleCollider2D>();
        collider.radius = 0.5f;
        collider.isTrigger = true;
        var corpse = go.AddComponent<PlayerTestCorpse>();
        InitializeCorpse(corpse, body);
        return corpse;
    }

    private static void InitializeCorpse(PlayerTestCorpse corpse, BodyDefinition body)
    {
        typeof(PlayerTestCorpse).GetField("body", Private).SetValue(corpse, body);
        typeof(PlayerTestCorpse).GetMethod("Awake", Private).Invoke(corpse, null);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
