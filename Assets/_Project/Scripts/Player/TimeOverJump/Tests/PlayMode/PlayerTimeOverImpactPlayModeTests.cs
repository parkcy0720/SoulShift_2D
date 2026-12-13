#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    public sealed class PlayerTimeOverImpactPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private GameObject flowObject, player, bankObject, cameraObject;
        private Component flow, bank, victim, fx;
        private static Type T(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object o, string name, params object[] args) => o.GetType().GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);
        private static object Get(object o, string name) => o.GetType().GetProperty(name).GetValue(o);
        private static object Field(object o, string name) => o.GetType().GetField(name, Any).GetValue(o);
        private static object Reason(string value) => Enum.Parse(T("Core.PauseReason"), value);
        private bool Playing => (bool)Get(fx, "IsPlaying");
        private bool Audible(string id) => bank.GetComponentsInChildren<AudioSource>().Any(s => s.isPlaying && s.clip != null && s.clip.name == id);
        private static bool IsCue(string id) => id == "boss.timeover_jump" || id == "boss.timeover_slam";

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            flowObject = new GameObject("TimeOverImpactFlow");
            flow = flowObject.AddComponent(T("Core.GameFlow"));
            Assert.That(Call(flow, "StartGame"), Is.True);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            player.transform.position = new Vector3(50f, 50f, 0f);
            cameraObject = new GameObject("ImpactCamera") { tag = "MainCamera" };
            cameraObject.transform.position = player.transform.position + Vector3.back * 10f;
            cameraObject.AddComponent<Camera>().orthographic = true;
            victim = player.GetComponent(T("Player.PlayerTimeOverDeath"));
            fx = player.GetComponent(T("Player.PlayerTimeOverImpactFx"));
            Assert.That(fx, Is.Not.Null, "실제 플레이어에 코드로 자동 연결한다");
            bankObject = new GameObject("ImpactSoundBank");
            bank = bankObject.AddComponent(T("Player.SoulSfx"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in new[] { player, bankObject, cameraObject, flowObject }) if (go != null) Object.DestroyImmediate(go);
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator Strike_PlaysAtPositionOnce_AndFinishesInRealTimeDuringSlow()
        {
            yield return null;
            Assert.That(Call(victim, "KillNow", "시간 종료 시험"), Is.True);
            Assert.That(Playing, Is.True);
            Assert.That((int)Get(fx, "PlayCount"), Is.EqualTo(1));
            Assert.That(((GameObject)Field(fx, "root")).transform.position, Is.EqualTo(player.transform.position));
            Assert.That(Audible("boss.timeover_slam"), Is.True);
            Assert.That(Call(victim, "KillNow", "중복"), Is.False);
            Assert.That((int)Get(fx, "PlayCount"), Is.EqualTo(1));
            Assert.That(Time.timeScale, Is.EqualTo(0.15f).Within(0.001f));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(Playing, Is.False, "슬로우를 따라 4초 넘게 늘어나지 않는다");
            Assert.That((bool)Get(flow, "IsSlowMotionActive"), Is.True);
        }

        // 리뷰(#760): 바닥 충격파 링은 캐릭터 뒤, 먼지·파편은 캐릭터 위(서리지대 #758과 같은 기준).
        [UnityTest, Timeout(15000)]
        public IEnumerator ShockwaveRing_SortsBehindCharacters_DustAndDebrisInFront()
        {
            yield return null;
            var characterOrder = player.GetComponent<SpriteRenderer>().sortingOrder;
            var ring = (SpriteRenderer)Field(fx, "ring");
            Assert.That(ring.sortingOrder, Is.LessThan(characterOrder), "링은 같은 곳의 보스·적을 가리지 않는다");
            foreach (var name in new[] { "dust", "debris" })
                foreach (var renderer in (SpriteRenderer[])Field(fx, name))
                    Assert.That(renderer.sortingOrder, Is.GreaterThan(characterOrder), name);
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator MenuPause_ClearsOnce_NotEveryFrame()
        {
            yield return null;
            Assert.That(Call(flow, "Pause", Reason("Menu")), Is.True);
            yield return null;
            Assert.That((bool)Field(fx, "wasPresentable"), Is.False, "정지로 연출할 수 없게 되면 한 번 정리하고 표시를 바꾼다");
            yield return null;
            yield return null;
            Assert.That((bool)Field(fx, "wasPresentable"), Is.False, "정지 동안 상태가 유지된다");
            Call(flow, "Resume", Reason("Menu"));
            yield return null;
            Assert.That((bool)Field(fx, "wasPresentable"), Is.True, "재개하면 다시 연출할 수 있다");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator TimeOverPause_AllowsJump_ButMenuPauseStopsAndRejectsIt()
        {
            yield return null;
            Assert.That(Call(flow, "Pause", Reason("TimeOver")), Is.True);
            T("Player.PlayerTimeOverDeath").GetMethod("PlayJumpSound").Invoke(null, null);
            Assert.That(Audible("boss.timeover_jump"), Is.True);
            Assert.That(Call(flow, "Pause", Reason("Menu")), Is.True);
            yield return null;
            Assert.That(Audible("boss.timeover_jump"), Is.False);
            var count = (int)Get(bank, "AcceptedCount");
            T("Player.PlayerTimeOverDeath").GetMethod("PlayJumpSound").Invoke(null, null);
            Assert.That((int)Get(bank, "AcceptedCount"), Is.EqualTo(count));
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator Restart_ClearsSoundsAndEffects_AndReusesPool()
        {
            yield return null;
            var root = (GameObject)Field(fx, "root");
            var count = root.GetComponentsInChildren<SpriteRenderer>(true).Length;
            Assert.That(Call(victim, "KillNow", "시간 종료"), Is.True);
            Call(flow, "Pause");
            Assert.That(Playing, Is.False);
            Assert.That(Audible("boss.timeover_slam"), Is.False);
            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Playing, Is.False);
            Assert.That(Call(victim, "KillNow", "두 번째 판"), Is.True);
            Assert.That(Field(fx, "root"), Is.SameAs(root));
            Assert.That(root.GetComponentsInChildren<SpriteRenderer>(true).Length, Is.EqualTo(count));
            yield return new WaitForSecondsRealtime(2.4f);
            Assert.That(Get(flow, "State").ToString(), Is.EqualTo("GameOver"));
            Assert.That(Playing, Is.False);
            Assert.That(bank.GetComponentsInChildren<AudioSource>().Any(s => s.isPlaying && s.clip != null && IsCue(s.clip.name)), Is.False);
        }

        [Test]
        public void GeneratedTextures_ArePointClampRgbaNoMipmapsAnd32Ppu()
        {
            foreach (var texture in (Texture2D[])Field(fx, "textures"))
            {
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
                Assert.That(texture.mipmapCount, Is.EqualTo(1));
                Assert.That(texture.format, Is.EqualTo(TextureFormat.RGBA32));
            }
            foreach (var sprite in (Sprite[])Field(fx, "sprites")) Assert.That(sprite.pixelsPerUnit, Is.EqualTo(32f));
        }
    }
}
#endif
