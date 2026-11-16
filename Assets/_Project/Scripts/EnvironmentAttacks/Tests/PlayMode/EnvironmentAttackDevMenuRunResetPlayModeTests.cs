#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.EnvironmentAttacks.Tests
{
    /// <summary>
    /// #456 리뷰 반영: 제공된 개발 메뉴(EnvironmentAttackDevMenu.Use)로 시작한 환경 공격이 실제 새 런 이벤트(GameOver→StartGame)에 정리된다.
    /// 개발 메뉴는 Editor 어셈블리의 internal이고 GameFlow는 Core라 모두 리플렉션으로 부른다.
    /// </summary>
    public sealed class EnvironmentAttackDevMenuRunResetPlayModeTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var a in Object.FindObjectsByType<PlayerEnvironmentAttack>(FindObjectsSortMode.None)) Object.DestroyImmediate(a.gameObject);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t != null && t.name.Contains("Telegraph")) Object.DestroyImmediate(t.gameObject);
        }

        [UnityTest]
        public IEnumerator DevMenuUse_ThenGameOverStartGame_LeavesNoActiveCast()
        {
            Time.timeScale = 1f;
            var flowType = Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var flowObject = new GameObject("DevMenu Flow");
            created.Add(flowObject);
            var flow = flowObject.AddComponent(flowType);
            Assert.That((bool)flowType.GetMethod("StartGame").Invoke(flow, null), Is.True);

            var cameraObject = new GameObject("DevMenuCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            // 화면 안 적 한 마리(환경 공격은 화면 안 적 위치로 범위를 정한다)
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(definition);
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = "enemy.devmenu.test";
            serialized.FindProperty("displayName").stringValue = "DevMenu Test";
            serialized.FindProperty("maxHealth").floatValue = 10000f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var enemyObject = new GameObject("DevMenuTarget");
            created.Add(enemyObject);
            enemyObject.AddComponent<CircleCollider2D>().radius = 0.25f;
            var health = enemyObject.AddComponent<EnemyHealth>();
            enemyObject.AddComponent<EnemyStatusEffects>();
            Assert.That(health.Initialize(definition), Is.True);

            var menu = Type.GetType("SoulShift.EnvironmentAttacks.EditorTools.EnvironmentAttackDevMenu, SoulShift.EnvironmentAttacks.Editor", true);
            menu.GetMethod("Use", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { EnvironmentAttackKind.BrazierFlame });
            var attack = Object.FindFirstObjectByType<PlayerEnvironmentAttack>();
            Assert.That(attack, Is.Not.Null);
            Assert.That(attack.ActiveCastCount, Is.EqualTo(1), "예고 시작");
            yield return null;
            Assert.That(attack.ActiveCastCount, Is.EqualTo(1));

            flowType.GetMethod("GameOver").Invoke(flow, null);
            Assert.That((bool)flowType.GetMethod("StartGame").Invoke(flow, null), Is.True);
            yield return null;

            Assert.That(attack.ActiveCastCount, Is.EqualTo(0), "새 판에 환경 공격이 남지 않는다");
        }
    }
}
#endif
