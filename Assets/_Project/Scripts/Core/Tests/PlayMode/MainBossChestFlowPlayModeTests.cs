#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>
    /// 실제 Main에서 보스 상자 흐름이 끝까지 이어지는지 확인한다(#461 완료 확인).
    /// 중간 보스 처치 → 상자 생성(B #448) → 개봉 → 선택창(D #463, Main 배치 #496) → 연결(B #500) →
    /// 환경 공격 슬롯 지급(B #467) → 아이템 칸 아이콘(D #501). 개봉은 E 입력 대신 TryOpen을 직접 부른다.
    /// </summary>
    public class MainBossChestFlowPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string fullName, string assembly = "Assembly-CSharp") => Type.GetType(fullName + ", " + assembly, true);
        private static object Get(object target, string property) => target.GetType().GetProperty(property, Flags).GetValue(target);
        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Flags).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);

        [UnityTest]
        public IEnumerator Main_MidBossChestConfirm_GrantsCoinsHpAndEnvironmentAttackToSlotWithIcon()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            try
            {
                var flow = Object.FindFirstObjectByType(Find("SoulShift.Core.GameFlow"));
                Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
                yield return null;

                // 1차 중간 보스(번호 0)가 플레이어 옆에서 죽은 것처럼 상자 생성기에 알린다.
                var player = GameObject.FindGameObjectWithTag("Player");
                var playerState = player.GetComponent(Find("SoulShift.Player.PlayerStateController"));
                var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                Assert.That(Call(playerState, "EnterBody", body), Is.EqualTo(true));
                Assert.That(Call(playerState, "TakeDamage", 50f), Is.EqualTo(true));
                var hpBefore = (float)Get(playerState, "CurrentHp");
                var spawner = (Component)Object.FindFirstObjectByType(Find("SoulShift.Bosses.BossChestSpawner"));
                Call(spawner, "OnBossKilled", 0, (Vector2)player.transform.position + Vector2.right, false);
                var chests = ((IEnumerable)Get(spawner, "Chests")).Cast<Component>().ToArray();
                Assert.That(chests.Length, Is.EqualTo(1), "중간 보스 처치 위치에 상자가 하나 생긴다.");
                var chest = chests[0];
                // 연결(ChestSelectionWiring)은 새 상자를 0.5초마다 찾아 구독한다. 실제 플레이처럼 상자까지 걸어갈 시간을 둔다.
                yield return new WaitForSecondsRealtime(0.6f);
                var wiring = (Component)Object.FindFirstObjectByType(Find("SoulShift.ChestWiring.ChestSelectionWiring"));
                Assert.That(wiring, Is.Not.Null, "연결이 Main에 자동 설치된다.");
                Assert.That((int)Get(wiring, "SubscribedCount"), Is.GreaterThanOrEqualTo(1), "새 상자를 구독했다.");

                var wallet = Object.FindFirstObjectByType(Find("SoulShift.Skills.CoinWallet", "SoulShift.Skills"));
                var before = (int)Get(wallet, "Balance");
                Assert.That(Call(chest, "TryOpen"), Is.EqualTo(true), "상자를 연다.");
                var controller = (Component)Object.FindFirstObjectByType(Find("SoulShift.UI.ChestSelectionController"));
                Assert.That(Get(controller, "IsOpen"), Is.EqualTo(true), "연결(#500)이 Main의 선택창(#496)을 연다.");
                Assert.That(Get(flow, "State").ToString(), Is.EqualTo("Pause"));

                Assert.That(Get(wallet, "Balance"), Is.EqualTo(before), "확인 전에는 코인을 지급하지 않는다.");
                Assert.That(Get(playerState, "CurrentHp"), Is.EqualTo(hpBefore), "확인 전에는 회복하지 않는다.");
                Assert.That(Get(controller, "ChosenIndex"), Is.EqualTo(-1));
                var confirm = (Button)controller.GetType().GetField("confirmButton", Flags).GetValue(controller);
                Assert.That(confirm.GetComponentInChildren<Text>(true).text, Is.EqualTo("확인"));
                // 열린 직후 0.5초는 확인을 막는다(#692). 실제 시간으로 기다린다.
                yield return new WaitForSecondsRealtime(0.55f);
                yield return null;
                confirm.onClick.Invoke();
                var after = (int)Get(wallet, "Balance");
                Assert.That(after, Is.GreaterThan(before));
                var hpAfter = (float)Get(playerState, "CurrentHp");
                Assert.That(hpAfter, Is.GreaterThan(hpBefore), "선택 정지 중 확인 한 번으로 회복한다.");
                Call(controller, "Confirm");
                Assert.That(Get(playerState, "CurrentHp"), Is.EqualTo(hpAfter), "회복 보상도 중복 지급하지 않는다.");
                Assert.That(Get(wallet, "Balance"), Is.EqualTo(after), "확인을 반복해도 코인을 중복 지급하지 않는다.");
                Assert.That(Get(controller, "IsOpen"), Is.EqualTo(false), "받으면 닫힌다.");
                Assert.That(Get(flow, "State").ToString(), Is.EqualTo("Play"));
                Assert.That(Get(chest, "IsConsumed"), Is.EqualTo(true), "상자는 다시 열리지 않는다.");

                var shop = (Component)Object.FindFirstObjectByType(Find("SoulShift.Skills.ShopInventory", "SoulShift.Skills"));
                var slot = Call(shop, "GetSlot", 0);
                Assert.That(Get(slot, "ProductId"), Is.EqualTo("env.brazier_flame"), "환경 공격이 첫 슬롯에 들어간다.");

                var slotsHud = (Component)Object.FindFirstObjectByType(Find("SoulShift.UI.ShopItemSlotsHud"));
                var icon = ((Transform)slotsHud.GetType().GetField("slotsRoot", Flags).GetValue(slotsHud)).Find("Item_1/Icon").GetComponent<Image>();
                Assert.That(icon.enabled, Is.True);
                Assert.That(icon.sprite, Is.Not.Null, "아이템 칸에 환경 공격 아이콘이 보인다(흰 칸이 아님).");
                StringAssert.Contains("BrazierFlame", icon.sprite.name);
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
