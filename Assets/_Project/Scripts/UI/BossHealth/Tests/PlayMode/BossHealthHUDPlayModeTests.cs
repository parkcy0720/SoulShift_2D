#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public class BossHealthHUDPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name));
        private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Field<T>(Component hud, string name) => (T)hud.GetType().GetField(name, Flags).GetValue(hud);
        private static T Property<T>(Component hud, string name) => (T)hud.GetType().GetProperty(name).GetValue(hud);

        [UnityTest]
        public IEnumerator Main_AllBossesDamageOverlapPauseReenableAndReset()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            // 이 테스트는 체력바만 본다. 등장 연출(보스 생성 지연)은 끄고 보스가 바로 나오게 한다.
            var arrivalPart = Source("Bosses.BossArrivalSequence");
            if (arrivalPart != null) ((Behaviour)arrivalPart).enabled = false;
            var flow = Source("Core.GameFlow");
            var director = Source("Bosses.BossDirector");
            var existingHUD = Source("UI.HUDController");
            var canvas = existingHUD.GetComponentInParent<Canvas>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            Assert.That(prefab, Is.Not.Null);
            // Main에 이미 배치돼 있으면(#327) 그 인스턴스를 쓴다.
            var placed = Source("UI.BossHealthHUD");
            var instance = placed != null ? placed.gameObject : Object.Instantiate(prefab, canvas.transform, false);
            var hud = instance.GetComponent(Find("UI.BossHealthHUD"));
            try
            {
                yield return null;
                Assert.That(Property<bool>(hud, "IsVisible"), Is.False);
                Call(flow, "StartGame");
                yield return null;
                var player = Source("Player.PlayerStateController");
                var stacks = player.GetComponent(Find("Player.PossessionStacks"));
                ScriptableObject body;
                var stackViews = Field<Text[]>(existingHUD, "possessionStackTexts");
                Assert.That(stacks, Is.Not.Null);
                body = (ScriptableObject)player.GetType().GetProperty("CurrentBody").GetValue(player);
                if (body == null)
                    body = UnityEditor.AssetDatabase.FindAssets("t:BodyDefinition").Select(g => UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(UnityEditor.AssetDatabase.GUIDToAssetPath(g)))
                        .First(b => (string)b.GetType().GetProperty("Id").GetValue(b) == "knight");
                var bodyId = (string)body.GetType().GetProperty("Id").GetValue(body);
                var stackIndex = System.Array.IndexOf(new[] { "knight", "mage", "assassin", "golem" }, bodyId);
                for (var n = 0; n < 50; n++) Call(stacks, "Announce", Call(stacks, "RecordPossession", body));
                Assert.That(stackViews[stackIndex].text, Is.EqualTo("MAX"), "실제 스택 이벤트가 UI를 갱신한다.");
                existingHUD.gameObject.SetActive(false);
                Call(stacks, "ResetForNewRun");
                existingHUD.gameObject.SetActive(true);
                var maxStacks = stacks.GetType().GetProperty("MaxStacks").GetValue(stacks);
                Assert.That(stackViews.All(v => v.text == $"0/{maxStacks}"), Is.True, "비활성 중 초기화도 다시 켜면 반영한다.");
                var actors = new EnemyHealth[3];
                for (var index = 0; index < 3; index++)
                {
                    Call(director, "OnBossTimeReached", index);
                    yield return null;
                    Assert.That(Property<int>(hud, "CurrentBossIndex"), Is.EqualTo(index));
                    Assert.That(Property<bool>(hud, "IsVisible"), Is.True);
                    var id = index == 0 ? "boss.mid1" : index == 1 ? "boss.mid2" : "boss.final";
                    actors[index] = Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None).First(h => h.Definition != null && h.Definition.Id == id);
                    Assert.That(Field<Text>(hud, "bossName").text, Is.EqualTo(Field<string[]>(hud, "bossDisplayNames")[index]), "#313: 보스 번호별 한글 이름을 쓴다.");
                    var max = actors[index].MaxHealth;
                    actors[index].IsInvulnerable = false;
                    Assert.That(actors[index].TryTakeDamage(new DamageInfo(max * 0.25f, instance)), Is.True);
                    yield return null;
                    Assert.That(Property<float>(hud, "DisplayedRatio"), Is.EqualTo(0.75f).Within(0.001f));
                    Assert.That(actors[index].MaxHealth, Is.EqualTo(max), "표시 기능은 보스 스탯을 변경하지 않는다.");
                    Assert.That(Field<Image>(hud, "damageFill").fillAmount, Is.GreaterThan(0.75f), "피해 잔상은 실제 체력보다 늦게 감소한다.");
                    if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                        Capture(canvas, "boss_" + index);
                }
                // HUD v2(#368): 체력판 위 카운트다운 판과 보스 이름이 겹치지 않는다.
                var timerText = Field<Text>(hud, "countdownText");
                var timerBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas.transform, timerText.rectTransform);
                var nameBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas.transform, Field<Text>(hud, "bossName").rectTransform);
                Assert.That(timerBounds.Intersects(nameBounds), Is.False, "카운트다운과 보스 이름은 겹치지 않는다.");
                var ratio = Property<float>(hud, "DisplayedRatio");
                Call(flow, "Pause");
                var trail = Field<Image>(hud, "damageFill").fillAmount;
                yield return null; yield return null;
                Assert.That(Property<bool>(hud, "IsVisible"), Is.True);
                Assert.That(Property<float>(hud, "DisplayedRatio"), Is.EqualTo(ratio));
                Assert.That(Field<Image>(hud, "damageFill").fillAmount, Is.EqualTo(trail));
                Call(hud, "Refresh", 0.1f);
                Assert.That(Field<Image>(hud, "damageFill").fillAmount, Is.EqualTo(trail), "잔상 지연 중에는 채움이 유지된다.");
                Call(hud, "Refresh", 0.3f);
                Call(hud, "Refresh", 1f);
                Assert.That(Field<Image>(hud, "damageFill").fillAmount, Is.EqualTo(ratio).Within(0.001f), "잔상은 지연 후 실제 체력으로 수렴한다.");
                Call(flow, "Resume");
                instance.SetActive(false); instance.SetActive(true);
                yield return null;
                Assert.That(Property<int>(hud, "CurrentBossIndex"), Is.EqualTo(2));
                actors[1].TryTakeDamage(new DamageInfo(100000f, instance));
                yield return null;
                Assert.That(Property<int>(hud, "CurrentBossIndex"), Is.EqualTo(2), "낮은 보스 처치는 현재 최종 보스 표시를 바꾸지 않는다.");
                actors[2].TryTakeDamage(new DamageInfo(100000f, instance));
                yield return null;
                Assert.That(Property<int>(hud, "CurrentBossIndex"), Is.EqualTo(0));
                actors[0].TryTakeDamage(new DamageInfo(100000f, instance));
                yield return null;
                Assert.That(Property<bool>(hud, "IsVisible"), Is.False);
                Call(flow, "GameOver");
                Assert.That(Property<bool>(hud, "IsVisible"), Is.False);
                Call(flow, "StartGame"); yield return null;
                Assert.That(Property<int>(hud, "CurrentBossIndex"), Is.EqualTo(-1));
                Call(director, "OnBossTimeReached", 0); yield return null;
                Assert.That(Property<bool>(hud, "IsVisible"), Is.True);
                Call(flow, "Clear");
                Assert.That(Property<bool>(hud, "IsVisible"), Is.False);
                Assert.That(instance.transform.GetSiblingIndex(), Is.GreaterThan(existingHUD.transform.GetSiblingIndex()));
                var vision = Source("UI.CollapseVisionMask");
                Assert.That(instance.transform.GetSiblingIndex(), Is.GreaterThan(vision.transform.GetSiblingIndex()));
                Assert.That(instance.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), Is.True);
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
        }

        private static void Capture(Canvas canvas, string name)
        {
            var camera = Camera.main;
            var oldTarget = camera.targetTexture;
            var mode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var oldScaleMode = scaler.uiScaleMode;
            var oldScale = scaler.scaleFactor;
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                var image = new Texture2D(640, 360, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); image.Apply();
                Directory.CreateDirectory("reports/HUD_InGame_Implementation");
                File.WriteAllBytes("reports/HUD_InGame_Implementation/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = oldTarget;
                canvas.renderMode = mode; canvas.worldCamera = oldCamera;
                scaler.uiScaleMode = oldScaleMode; scaler.scaleFactor = oldScale;
                RenderTexture.ReleaseTemporary(rt);
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
#endif
