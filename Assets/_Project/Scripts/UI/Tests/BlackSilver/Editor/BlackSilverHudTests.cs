using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public class BlackSilverHudTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string HudPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
        private static Type Runtime(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Field(object o, string name) => o.GetType().GetField(name, Flags)?.GetValue(o);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, Flags).SetValue(o, value);

        [Test]
        public void HudPrefab_UsesStackPanelAndIndependentCenteredPlayTime()
        {
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
            Assert.That(hud.transform.Find("PlayerStatus").GetComponent<Image>().sprite.name, Is.EqualTo("SoulUI_BS_Stacks"));
            var panel = hud.transform.Find("PlayTimePanel") as RectTransform;
            Assert.That(panel, Is.Not.Null);
            Assert.That(panel.anchorMin, Is.EqualTo(new Vector2(.5f, 1f)));
            Assert.That(panel.anchoredPosition, Is.EqualTo(new Vector2(0f, -8f)));
            Assert.That(panel.sizeDelta, Is.EqualTo(new Vector2(110f, 20f)));
            foreach (var path in new[] { "BodyGroup/Portrait", "BodyGroup/BodyName", "SoulGroup/SoulPortrait", "SoulGroup/SoulLabel" })
            {
                var old = hud.transform.Find(path);
                Assert.That(old == null || !old.gameObject.activeSelf, Is.True, path);
            }
        }

        [Test]
        public void BossPrefab_IsCompactAndTimerHasNoSeparateFrame()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/BossHealthHUD.prefab");
            var rect = (RectTransform)prefab.transform;
            Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(200, 28)));
            Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(0, -32)));
            Assert.That(prefab.transform.Find("BossBar/Frame").GetComponent<Image>().sprite.name, Is.EqualTo("SoulUI_BS_BossCompact"));
            var icon = prefab.transform.Find("BossBar/BossIcon");
            Assert.That(icon == null || !icon.gameObject.activeSelf, Is.True);
            var hud = prefab.GetComponent(Runtime("UI.BossHealthHUD"));
            Assert.That(Field(hud, "countdownText"), Is.Not.Null);
            var oldTimer = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath).transform.Find("RunTime");
            Assert.That(oldTimer == null || !oldTimer.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void StackView_ReadsFourActualCountsAndMaxThenReset()
        {
            var holder = new GameObject("InactiveHudTest"); holder.SetActive(false);
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(HudPath), holder.transform);
            var actor = new GameObject("StackActor"); actor.SetActive(false);
            var stacks = actor.AddComponent(Runtime("Player.PossessionStacks"));
            var hud = instance.GetComponent(Runtime("UI.HUDController"));
            var body = ScriptableObject.CreateInstance(Runtime("Player.BodyDefinition"));
            try
            {
                var id = new SerializedObject(body); id.FindProperty("id").stringValue = "knight"; id.ApplyModifiedPropertiesWithoutUndo();
                var sourceField = hud.GetType().GetField("possessionStacks", Flags);
                Assert.That(sourceField, Is.Not.Null, "HUD must consume the existing stack source.");
                sourceField.SetValue(hud, stacks);
                var refresh = hud.GetType().GetMethod("RefreshPossessionStacks", Flags);
                var views = (Text[])Field(hud, "possessionStackTexts");
                refresh.Invoke(hud, null);
                foreach (var view in views) Assert.That(view.text, Is.EqualTo("0/50"));
                var record = stacks.GetType().GetMethod("RecordPossession");
                for (var i = 0; i < 50; i++) record.Invoke(stacks, new object[] { body });
                refresh.Invoke(hud, null);
                Assert.That(views[0].text, Is.EqualTo("MAX"));
                for (var i = 1; i < 4; i++) Assert.That(views[i].text, Is.EqualTo("0/50"));
                stacks.GetType().GetMethod("ResetForNewRun").Invoke(stacks, null); refresh.Invoke(hud, null);
                Assert.That(views[0].text, Is.EqualTo("0/50"));
            }
            finally { Object.DestroyImmediate(holder); Object.DestroyImmediate(actor); Object.DestroyImmediate(body); }
        }

        [Test]
        public void Countdown_OnlyShowsTheDisplayedLimitedEncounterAndRoundsUp()
        {
            var method = Runtime("UI.BossHealthHUD").GetMethod("CountdownText", BindingFlags.Public | BindingFlags.Static);
            Assert.That(method, Is.Not.Null);
            string Show(int displayed, int encounter, bool active, bool limited, float seconds) =>
                (string)method.Invoke(null, new object[] { displayed, encounter, active, limited, seconds });
            Assert.That(Show(0, 0, true, true, 77.1f), Is.EqualTo("남은 시간 01:18"));
            Assert.That(Show(1, 0, true, true, 77.1f), Is.Empty, "Overlapping bosses must not borrow another boss's timer.");
            Assert.That(Show(2, 2, true, false, 0), Is.Empty);
            Assert.That(Show(0, 0, false, true, 78), Is.Empty);
            Assert.That(Show(0, 0, true, true, float.NaN), Is.Empty);
        }

        [Test]
        public void CollapseTime_IsDerivedFromConfiguredDurationWithoutChangingGauge()
        {
            var actor = new GameObject("InactiveCollapseActor"); actor.SetActive(false);
            try
            {
                var collapse = actor.AddComponent(Runtime("Player.CollapseSystem"));
                Set(collapse, "durationSeconds", 90f); Set(collapse, "value", 50f);
                var property = collapse.GetType().GetProperty("RemainingSeconds");
                Assert.That(property, Is.Not.Null);
                Assert.That((float)property.GetValue(collapse), Is.EqualTo(45f));
                Assert.That((float)Field(collapse, "value"), Is.EqualTo(50f));
            }
            finally { Object.DestroyImmediate(actor); }
        }
    }
}
