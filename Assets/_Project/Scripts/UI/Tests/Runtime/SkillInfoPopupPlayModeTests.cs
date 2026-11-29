#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>#634: 보유 스킬 아이콘을 클릭하면 정보가 보이고, 정지·재시작·스킬 변화에서 남지 않는다.</summary>
    public sealed class SkillInfoPopupPlayModeTests
    {
        private const string RealSkill = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_OrbitingSwords.asset";
        private readonly List<Object> cleanup = new List<Object>();
        private Component flow, popup;
        private SkillInventory inventory;
        private Image[] icons;
        private RectTransform canvasRect;
        private float previousScale;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            previousScale = Time.timeScale;
            flow = New("InfoFlow").AddComponent(Type("SoulShift.Core.GameFlow"));
            inventory = New("InfoInventory").AddComponent<SkillInventory>();
            var canvas = New("InfoCanvas");
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640, 360);
            canvasRect = (RectTransform)canvas.transform;
            icons = new Image[3];
            for (var index = 0; index < icons.Length; index++)
            {
                var go = new GameObject("Icon_" + index, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvas.transform, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(24f, 24f);
                rect.anchoredPosition = new Vector2(20f + index * 30f, 20f);
                icons[index] = go.GetComponent<Image>();
            }

            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            var attach = Type("SoulShift.UI.SkillInfoPopup").GetMethod("Attach");
            popup = (Component)attach.Invoke(null, new object[] { canvas, flow, inventory, icons, null });
            Assert.That(popup, Is.Not.Null);
            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
            Time.timeScale = previousScale;
        }

        [UnityTest]
        public IEnumerator ClickingOwnedIconShowsInfoAndSecondClickClosesAndEmptySlotDoesNothing()
        {
            var skill = Skill("info_0");
            inventory.TryStore(skill, 3, out _);
            Click(2);
            Assert.That(IsOpen, Is.False, "빈 칸은 열리지 않는다.");
            Click(0);
            Assert.That(IsOpen, Is.True);
            Assert.That(Label("NameLabel"), Is.EqualTo(skill.DisplayName));
            Assert.That(Label("LevelLabel"), Is.EqualTo("Lv.3 / 10"));
            skill.TryGetLevelData(3, out var data);
            Assert.That(Label("DescriptionLabel"), Is.EqualTo(data.Description));
            var rect = (RectTransform)popup.transform.Find("SkillInfoPopup");
            var inner = new Vector3[4]; var outer = new Vector3[4];
            rect.GetWorldCorners(inner); canvasRect.GetWorldCorners(outer);
            Assert.That(inner[0].x, Is.GreaterThanOrEqualTo(outer[0].x - 0.01f));
            Assert.That(inner[2].x, Is.LessThanOrEqualTo(outer[2].x + 0.01f));
            Assert.That(inner[2].y, Is.LessThanOrEqualTo(outer[2].y + 0.01f));
            Click(0);
            Assert.That(IsOpen, Is.False, "같은 칸을 다시 누르면 닫힌다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator LevelChangeRefreshesAndRemovalOrReplacementClosesIt()
        {
            inventory.TryStore(Skill("info_0"), 1, out _);
            inventory.TryStore(Skill("info_1"), 2, out _);
            Click(0);
            Assert.That(Label("LevelLabel"), Is.EqualTo("Lv.1 / 10"));
            Assert.That(inventory.TrySetLevel(0, 4), Is.True);
            Assert.That(IsOpen, Is.True);
            Assert.That(Label("LevelLabel"), Is.EqualTo("Lv.4 / 10"), "같은 스킬의 레벨 변화는 내용을 맞춘다.");
            Click(1);
            Assert.That(Label("NameLabel"), Is.EqualTo(inventory.Slots[1].Definition.DisplayName), "다른 칸을 누르면 그 칸으로 바뀐다.");
            Assert.That(inventory.TryRemoveAt(1, out _), Is.True);
            Assert.That(IsOpen, Is.False, "보던 스킬이 사라지면 닫힌다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseStateChangeAndNewRunLeaveNoInfoBehind()
        {
            inventory.TryStore(Skill("info_0"), 1, out _);
            Click(0);
            Assert.That(IsOpen, Is.True);
            Assert.That(Call(flow, "Pause"), Is.EqualTo(true));
            Assert.That(IsOpen, Is.False, "일시정지하면 닫힌다.");
            Click(0);
            Assert.That(IsOpen, Is.False, "정지 중에는 열리지 않는다.");
            Assert.That(Call(flow, "Resume"), Is.EqualTo(true));
            Click(0);
            Assert.That(IsOpen, Is.True);
            Assert.That(Call(flow, "Pause"), Is.EqualTo(true));
            Assert.That(Call(flow, "BackToStart"), Is.EqualTo(true));
            Assert.That(IsOpen, Is.False, "시작 화면으로 가면 닫힌다.");
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(IsOpen, Is.False, "새 판에 이전 정보가 남지 않는다.");
            yield return null;
        }

        private bool IsOpen => (bool)popup.GetType().GetProperty("IsOpen").GetValue(popup);
        private string Label(string property) => (string)popup.GetType().GetProperty(property).GetValue(popup);

        private void Click(int index)
        {
            var data = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(icons[index].gameObject, data, ExecuteEvents.pointerClickHandler);
        }

        private GameObject New(string name) { var go = new GameObject(name); cleanup.Add(go); return go; }
        private static Type Type(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType(name)).First(x => x != null);
        private static object Call(object target, string name) => target.GetType().GetMethod(name, System.Type.EmptyTypes).Invoke(target, null);

        private SkillDefinition Skill(string id)
        {
            var skill = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SkillDefinition>(RealSkill));
            cleanup.Add(skill);
            var so = new SerializedObject(skill);
            so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
            return skill;
        }
    }
}
#endif
