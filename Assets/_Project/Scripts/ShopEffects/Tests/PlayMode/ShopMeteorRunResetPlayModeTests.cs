#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.ShopEffects.Tests
{
    /// <summary>
    /// #449 리뷰 반영: ShopMeteorEffect 한 개만 붙인 공식 설치 경로에서 실제 새 런 이벤트(GameOver→StartGame)로
    /// 낙하 본체와 폭발 표시가 모두 정리되는지 확인한다(GameFlow는 Core라 리플렉션).
    /// </summary>
    public sealed class ShopMeteorRunResetPlayModeTests
    {
        private readonly List<Object> created = new List<Object>();
        private Component flow;
        private ShopMeteorEffect effect;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var type = Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var flowObject = new GameObject("MeteorReset Flow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(type);
            Assert.That((bool)type.GetMethod("StartGame").Invoke(flow, null), Is.True);

            var cameraObject = new GameObject("MeteorResetCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var effectObject = new GameObject("MeteorResetEffect");
            created.Add(effectObject);
            effect = effectObject.AddComponent<ShopMeteorEffect>(); // 컴포넌트 한 개만
            effect.SetRandomSource(() => 0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            DestroyLeftovers();
        }

        private static void DestroyLeftovers()
        {
            foreach (var r in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (r.name.StartsWith("ShopEffectFlash") || r.name.StartsWith("ShopMeteorBody")) Object.DestroyImmediate(r.gameObject);
        }

        private void NewRun()
        {
            var type = flow.GetType();
            type.GetMethod("GameOver").Invoke(flow, null);
            Assert.That((bool)type.GetMethod("StartGame").Invoke(flow, null), Is.True);
        }

        private static int Count(string prefix) =>
            Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(r => r.name.StartsWith(prefix));

        [Test]
        public void SingleComponent_AutoBindsRunReset()
        {
            Assert.That(effect.Cast(), Is.True);
            effect.Advance(0.05f);
            Assert.That(effect.ActiveRunCount, Is.EqualTo(1));

            NewRun();

            Assert.That(effect.ActiveRunCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator FirstImpact_ThenNewRun_RemovesBodyAndBlastFlash()
        {
            Assert.That(effect.Cast(), Is.True);
            effect.Advance(0.01f);               // 첫 운석 생성
            Assert.That(Count("ShopMeteorBody"), Is.EqualTo(1));
            effect.Advance(1f); // 첫 착탄 이후(폭발 표시 존재) 다른 운석도 진행 중
            Assert.That(Count("ShopEffectFlash"), Is.GreaterThan(0), "폭발 표시가 있어야 한다");

            NewRun();
            yield return null; // Destroy는 프레임 끝에 처리된다

            Assert.That(Count("ShopEffectFlash"), Is.EqualTo(0));
            Assert.That(Count("ShopMeteorBody"), Is.EqualTo(0));
            Assert.That(effect.ActiveRunCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Disable_RemovesBlastFlash()
        {
            Assert.That(effect.Cast(), Is.True);
            effect.Advance(1f);
            Assert.That(Count("ShopEffectFlash"), Is.GreaterThan(0));
            effect.enabled = false;
            yield return null;
            Assert.That(Count("ShopEffectFlash"), Is.EqualTo(0));
        }
    }
}
#endif
