using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public sealed class QuickBuyShopPlayModeTests
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Component view, flow, controller;
        ShopInventory inventory;
        CoinWallet wallet;
        static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp");
        static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
        static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
        static T Prop<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        [UnitySetUp] public IEnumerator SetUp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var type = Find("UI.QuickBuyShopView");
            Assert.That(type, Is.Not.Null, "승인된 하단 빠른 구매 뷰가 구현되어야 한다.");
            view = Object.FindFirstObjectByType(type, FindObjectsInactive.Include) as Component;
            Assert.That(view, Is.Not.Null, "Main에 빠른 구매 UI가 연결되어야 한다.");
            flow = Object.FindFirstObjectByType(Find("Core.GameFlow")) as Component;
            controller = Object.FindFirstObjectByType(Find("UI.InGameShopController")) as Component;
            inventory = Object.FindFirstObjectByType<ShopInventory>();
            wallet = Object.FindFirstObjectByType<CoinWallet>();
            Call(flow, "StartGame");
            yield return null;
            wallet.TryAdd(10000);
            // 실제 사용자처럼 아이템 영역에 올린 뒤 하단 구매 핸들을 눌러 연다(올리기만으로는 열리지 않는다, #559).
            Call(view, "EnterArea", 1);
            Field<Button>(view, "openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller, "IsOpen"), Is.True, "핸들 클릭으로 열린다.");
            yield return null;
        }
        [TearDown] public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            Time.timeScale = 1;
        }
        [UnityTest] public IEnumerator ApprovedTopButton_KeepsInventory_AndOpensAboveTheBottomHud()
        {
            var hud=(Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            var handle=Field<Button>(view,"openHandle");
            Assert.That(handle.name,Is.EqualTo("ShopButton"));
            Assert.That(handle.transform.parent,Is.SameAs(hud.transform));
            Assert.That(Field<Button>(controller,"openButton"),Is.SameAs(handle));
            Assert.That(hud.transform.Find("BottomPanel/QuickBuyHandle"),Is.Null);
            Assert.That(hud.transform.Find("BottomPanel/ItemSlots").Cast<Transform>().Count(t=>t.name.StartsWith("Item_")),Is.EqualTo(6));
            inventory.TryPurchase(ShopProductIds.HealthPotion); inventory.TryPurchase(ShopProductIds.HealthPotion);
            inventory.TryPurchase(ShopProductIds.Shield); wallet.TrySpend(wallet.Balance-583);
            yield return new WaitForSecondsRealtime(.16f);
            var flyout=Field<RectTransform>(view,"flyout");
            Assert.That(flyout.anchoredPosition.y,Is.EqualTo(-34).Within(.1f));
            Assert.That(((RectTransform)handle.transform).anchoredPosition,Is.EqualTo(new Vector2(-8,-8)));
            Assert.That(handle.transform.Find("Pouch"),Is.Null);
            Assert.That(handle.transform.Find("Label").GetComponent<Text>().text,Is.EqualTo("상점"));
            Assert.That(handle.transform.Find("Chevron").GetComponent<Image>().sprite,Is.Not.Null);
            Assert.That(hud.transform.Find("StackTitle"),Is.Null);
            Capture("shop_one_row_open");
            Call(controller,"Close"); yield return null; Capture("shop_one_row_closed");
            ExecuteEvents.Execute(handle.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.Null,"Top entry clears keyboard focus just like the old handle.");
            Assert.That(Time.timeScale,Is.Zero);
        }
        [UnityTest] public IEnumerator Purchase_UpdatesWalletInventoryAndVisibleSlot()
        {
            Call(view, "SelectProduct", ShopProductIds.HealthPotion);
            var before = wallet.Balance;
            Field<Button>(view, "buyButton").onClick.Invoke();
            Assert.That(wallet.Balance, Is.EqualTo(before - 50));
            Assert.That(inventory.CountOf(ShopProductIds.HealthPotion), Is.EqualTo(1));
            Assert.That(Field<Text>(view, "stockText").text, Does.Contain("1 / 5"));
            var slotsHud = Object.FindFirstObjectByType(Find("UI.ShopItemSlotsHud")) as Component;
            Assert.That(Field<Transform>(slotsHud, "slotsRoot").Find("Item_1/Count").GetComponent<Text>().text, Is.EqualTo("1"));
            yield return null;
        }
        [UnityTest] public IEnumerator MovementKeysThenSpace_PurchasesOnceThroughMainShop()
        {
            var tiles = Field<Array>(view, "products");
            var first = tiles.GetValue(0);
            var second = tiles.GetValue(1);
            string ProductId(object tile) => (string)tile.GetType().GetField("productId").GetValue(tile);
            Call(view, "SelectProduct", ProductId(first));
            var product = inventory.FindProduct(ProductId(second));
            var before = wallet.Balance;
            yield return PressKeys(UnityEngine.InputSystem.Key.D);
            Assert.That(Field<string>(view, "selectedId"), Is.EqualTo(product.Id));
            yield return PressKeys(UnityEngine.InputSystem.Key.Space);
            Assert.That(wallet.Balance, Is.EqualTo(before - product.Price));
            Assert.That(Prop<bool>(controller, "IsOpen"), Is.True);
        }
        [UnityTest] public IEnumerator MovementKeysThenEnter_PurchasesOnceThroughMainShop([Values(UnityEngine.InputSystem.Key.Enter, UnityEngine.InputSystem.Key.NumpadEnter)] UnityEngine.InputSystem.Key confirm)
        {
            // #775: Space뿐 아니라 Enter(본체·숫자패드)로도 고른 상품을 한 번 산다.
            var tiles = Field<Array>(view, "products");
            var first = tiles.GetValue(0);
            var second = tiles.GetValue(1);
            string ProductId(object tile) => (string)tile.GetType().GetField("productId").GetValue(tile);
            Call(view, "SelectProduct", ProductId(first));
            var product = inventory.FindProduct(ProductId(second));
            var before = wallet.Balance;
            yield return PressKeys(UnityEngine.InputSystem.Key.D);
            Assert.That(Field<string>(view, "selectedId"), Is.EqualTo(product.Id));
            yield return PressKeys(confirm);
            Assert.That(wallet.Balance, Is.EqualTo(before - product.Price), $"{confirm}로 한 번 구매한다.");
            Assert.That(Prop<bool>(controller, "IsOpen"), Is.True, "구매해도 상점은 열린 채로 있다.");
        }
        [UnityTest] public IEnumerator DeveloperWindowCoinButton_UsesTheMainShopWallet()
        {
            Call(controller, "Close");
            var bootstrap = Find("Player.DeveloperMode.DeveloperWindowBootstrap");
            var window = (Component)bootstrap.GetMethod("TrySpawn").Invoke(null, null);
            Assert.That(window, Is.Not.Null);
            Assert.That(Call(window, "Open"), Is.True);
            Call(window, "ShowTab", 2);
            var grant = window.GetComponentsInChildren<Button>().Single(button => button.name == "GrantCoins");
            var before = wallet.Balance;

            grant.onClick.Invoke();
            Assert.That(wallet.Balance, Is.EqualTo(before + 100));
            Assert.That(Time.timeScale, Is.Zero);
            Call(window, "Close");
            Assert.That(Call(window, "TryGrantCoins", 100), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(before + 100));
            yield return null;
        }
        [UnityTest] public IEnumerator WalletChange_EnablesPurchaseWithoutReselecting()
        {
            Call(view, "SelectProduct", ShopProductIds.HealthPotion);
            wallet.TrySpend(wallet.Balance);
            Assert.That(Field<Button>(view, "buyButton").interactable, Is.False);
            Assert.That(Field<Text>(view, "reasonText").text, Does.Contain("코인"));
            wallet.TryAdd(50);
            Assert.That(Field<Button>(view, "buyButton").interactable, Is.True);
            yield return null;
        }
        [UnityTest] public IEnumerator HoldAndRunLimits_DisablePurchaseAndKeepCoins()
        {
            for (var i=0;i<5;i++) inventory.TryPurchase(ShopProductIds.HealthPotion);
            Call(view, "SelectProduct", ShopProductIds.HealthPotion);
            Assert.That(Field<Button>(view,"buyButton").interactable, Is.False);
            var before = wallet.Balance;
            Call(view,"PurchaseSelected");
            Assert.That(wallet.Balance, Is.EqualTo(before));
            for (var i=0;i<5;i++) inventory.TryPurchase(ShopProductIds.MaxHealthUp);
            Call(view, "SelectProduct", ShopProductIds.MaxHealthUp);
            Assert.That(Field<Button>(view,"buyButton").interactable, Is.False);
            Assert.That(Field<Text>(view,"reasonText").text, Does.Contain("5회"));
            yield return null;
        }
        [UnityTest] public IEnumerator SkillArea_DoesNotBecomeAShopHoverTarget()
        {
            Call(controller,"Close");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var hud=(Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            var skill=hud.GetComponentsInChildren<RectTransform>().First(r=>r.name=="Slot_02");
            var point=RectTransformUtility.WorldToScreenPoint(null,skill.TransformPoint(skill.rect.center));
            var hits=new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            Assert.That(hits.Any(h=>h.gameObject.GetComponent(Find("UI.QuickBuyHoverArea"))!=null),Is.False,"스킬 영역에 마우스를 올려도 상점이 열리지 않아야 한다.");
        }
        [UnityTest] public IEnumerator FullSlots_AllowExistingKindsAndInstantProducts()
        {
            inventory.TryPurchase(ShopProductIds.HealthPotion);
            inventory.TryPurchase(ShopProductIds.Shield);
            inventory.TryPurchase(ShopProductIds.Meteor);
            inventory.TryPurchase(ShopProductIds.Freeze);
            inventory.TryGrant("env.test1");
            inventory.TryGrant("env.test2");
            Call(view,"SelectProduct",ShopProductIds.Teleport);
            Assert.That(Field<Button>(view,"buyButton").interactable, Is.False);
            Assert.That(Field<Text>(view,"reasonText").text, Does.Contain("슬롯"));
            foreach(var id in new[]{ShopProductIds.HealthPotion,ShopProductIds.MaxHealthUp,ShopProductIds.ResurrectionTicket})
            {
                Call(view,"SelectProduct",id);
                Assert.That(Field<Button>(view,"buyButton").interactable, Is.True, id);
            }
            yield return null;
        }
        [UnityTest] public IEnumerator HoverTransition_KeepsShopPausedThenClosesUsingRealTime()
        {
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            Call(view,"ExitArea",1);
            yield return new WaitForSecondsRealtime(0.1f);
            Call(view,"EnterArea",2);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.True);
            Call(view,"ExitArea",2);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            Call(view,"EnterArea",1);
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.False, "자동 닫기 뒤 다시 올려도 열리지 않는다(클릭으로만 연다).");
            Field<Button>(view,"openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.True, "자동 닫기 후에도 핸들 클릭으로 다시 열린다.");
        }
        [UnityTest] public IEnumerator Main_HasCompactFlyoutAndCanOpenByClickAfterRunReset()
        {
            var overlay=controller.GetComponent<Image>();
            Assert.That(overlay==null || !overlay.enabled || !overlay.raycastTarget, Is.True, "상점 전체 화면 덮개는 없어야 한다.");
            Assert.That(controller.GetComponentsInChildren<Button>(true).Count(b=>b.name.StartsWith("Product_")), Is.EqualTo(7));
            inventory.TryPurchase(ShopProductIds.HealthPotion);
            inventory.TryPurchase(ShopProductIds.HealthPotion);
            inventory.TryPurchase(ShopProductIds.Shield);
            wallet.TrySpend(wallet.Balance-583);
            yield return new WaitForSecondsRealtime(.15f);
            Capture("quickbuy_open");
            wallet.TrySpend(wallet.Balance);
            Capture("quickbuy_coins_low");
            Call(flow,"BackToStart");
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.False);
            Call(flow,"StartGame");
            yield return null;
            Call(view,"EnterArea",3);
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.False, "새 판에서도 올리기만으로는 열리지 않는다.");
            Field<Button>(view,"openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.True);
        }
        static void Capture(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var camera=Camera.main;
            var canvas=((Component)Object.FindFirstObjectByType(Find("UI.QuickBuyShopView"))).GetComponentInParent<Canvas>().rootCanvas;
            var target=camera.targetTexture;
            var mode=canvas.renderMode;
            var oldCamera=canvas.worldCamera;
            var scaler=canvas.GetComponent<CanvasScaler>();
            var scaleMode=scaler.uiScaleMode;
            var scale=scaler.scaleFactor;
            var rt=RenderTexture.GetTemporary(640,360,24);
            var active=RenderTexture.active;
            try
            {
                camera.targetTexture=rt;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;scaler.scaleFactor=1;
                Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                var image=new Texture2D(640,360,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,640,360),0,0);image.Apply();
                Directory.CreateDirectory("reports/QuickBuy_Implementation");
                File.WriteAllBytes("reports/QuickBuy_Implementation/"+name+".png",image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active=active;camera.targetTexture=target;
                canvas.renderMode=mode;canvas.worldCamera=oldCamera;
                scaler.uiScaleMode=scaleMode;scaler.scaleFactor=scale;RenderTexture.ReleaseTemporary(rt);
            }
        }
        [UnityTest] public IEnumerator ClosedShop_DoesNotReopenWhenPointerHandsOffToHandle()
        {
            Call(view,"EnterArea",2);
            Call(view,"ExitArea",1);
            Call(controller,"Close");
            // 숨겨진 flyout 아래 구매 핸들이 새 raycast 대상이 되는 같은 프레임.
            Call(view,"ExitArea",2);
            Call(view,"EnterArea",3);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"닫은 직후 아래의 핸들로 포인터가 넘어가도 다시 열리지 않는다.");
            Call(view,"ExitArea",3);
            yield return null;
            Call(view,"EnterArea",1);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"영역을 벗어났다가 다시 와도 올리기만으로는 열리지 않는다.");
        }
        [UnityTest] public IEnumerator ClosedShop_ExplicitHandleClickCanReopenDuringHoverBlock()
        {
            Call(view,"EnterArea",2);
            Call(view,"ExitArea",1);
            Call(controller,"Close");
            Call(view,"ExitArea",2);
            Call(view,"EnterArea",3);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False);
            Field<Button>(view,"openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"명시적으로 누른 구매 핸들은 즉시 다시 연다.");
            yield return null;
        }
        [UnityTest] public IEnumerator StaleHoverFromPreviousOpen_DoesNotBlockAutoCloseAfterReopen()
        {
            // 리뷰(#489): 카드 위에서 ESC·닫기로 닫혀 Exit를 못 받은 영역이 남으면, 다시 연 뒤 자동 닫힘이 막혔다.
            Call(view,"EnterArea",2);
            Call(controller,"Close");
            yield return null;
            yield return null;
            Field<Button>(view,"openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True);
            Call(view,"EnterArea",1);
            Call(view,"ExitArea",1);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return null;
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"새로 연 뒤에는 이전 영역 기록 없이 이탈 시 닫힌다.");
        }
        [UnityTest] public IEnumerator HoverWhileOpeningIsBlocked_KeepsAreaRecords()
        {
            // 리뷰(#489 2차): 열 수 없는 동안(메뉴 정지 등) 영역 A→B로 옮기면 A 기록이 지워져 B만 벗어나도 닫힘 타이머가 돌았다.
            Call(view,"ExitArea",1);
            Call(controller,"Close");
            yield return null;
            yield return null;
            var menu = Enum.Parse(Find("Core.PauseReason"), "Menu");
            Assert.That(Call(flow,"Pause",menu), Is.EqualTo(true));
            Call(view,"EnterArea",1);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"메뉴 위에서는 열지 않는다.");
            Call(view,"EnterArea",2);
            Call(view,"ExitArea",2);
            Assert.That(float.IsPositiveInfinity(Field<float>(view,"closeAt")),Is.True,"아직 영역 1 위에 있으므로 닫힘 타이머를 시작하지 않는다.");
            Call(flow,"Resume",menu);
        }
        [UnityTest] public IEnumerator ClickOpen_DoesNotPreselectCloseButton()
        {
            // 리뷰(#489 2차): 상점이 닫기 버튼을 선택해 두면 열린 직후 Space·Enter로 바로 닫혔다.
            Call(view,"ExitArea",1);
            Call(controller,"Close");
            yield return null;
            yield return null;
            Assert.That(EventSystem.current, Is.Not.Null, "Main에는 EventSystem이 있다.");
            Field<Button>(view,"openHandle").onClick.Invoke();
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null, "마우스로 연 하단 상점은 버튼을 미리 선택하지 않는다.");
        }
        [UnityTest] public IEnumerator CloseAndDisable_ReleaseOnlyShopPause()
        {
            var reason = Enum.Parse(Find("Core.PauseReason"), "Menu");
            Call(flow,"Pause",reason);
            Call(view,"PurchaseSelected");
            Assert.That(inventory.CountOf(ShopProductIds.HealthPotion), Is.Zero, "메뉴 위에서 결제하지 않는다.");
            ((Behaviour)view).enabled=false;
            Assert.That(Prop<bool>(controller,"IsOpen"), Is.False);
            Assert.That((bool)Call(flow,"IsPausedFor", reason), Is.True);
            yield return null;
        }
        [UnityTest] public IEnumerator ClosedOverCard_NeverReopensOverHandleEvenAfterPointerMoves()
        {
            // 리뷰(#489 후속): 카드 위에서 ESC로 닫으면 숨은 카드에서 Exit가 오지 않아 영역 기록이 남고, 핸들로 옮겨도 다시 열리지 않았다.
            // 포커스 없는 batch 실행에서도 가상 마우스 위치가 초기화되지 않게 한다(다른 입력 시험과 같은 설정).
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
            try
            {
                MoveMouse(mouse, new Vector2(320f, 200f));
                Call(view,"EnterArea",2);
                Call(view,"ExitArea",1);
                Call(controller,"Close");
                yield return null;
                Call(view,"EnterArea",3); // 숨은 카드 아래 핸들이 포인터 밑으로 들어온다(포인터는 그대로).
                yield return null;
                yield return null;
                Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"포인터가 움직이지 않았으면 다시 열지 않는다.");
                MoveMouse(mouse, new Vector2(330f, 200f));
                yield return null;
                Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"핸들 위에서 포인터를 움직여도 올리기만으로는 다시 열리지 않는다(#559).");
                Call(view,"ExitArea",3);
                yield return new WaitForSecondsRealtime(0.35f);
                yield return null;
                Assert.That(Prop<bool>(controller,"IsOpen"),Is.False);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }
        [UnityTest] public IEnumerator ItemAreaClick_OpensEvenWhileHoverIsBlocked()
        {
            // 리뷰(#489 후속): #488 "아이템창에 마우스를 올리거나 클릭하면 펼침". 아이템 6칸 영역 클릭도 핸들 클릭처럼 연다.
            Call(view,"EnterArea",2);
            Call(view,"ExitArea",1);
            Call(controller,"Close");
            yield return null;
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False);
            var hud=(Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            var area=hud.GetComponentsInChildren<Transform>(true).First(t=>t.name=="QuickBuyItemArea").GetComponent(Find("UI.QuickBuyHoverArea"));
            ExecuteEvents.Execute(area.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"아이템 칸을 클릭하면 연다.");
        }
        [UnityTest] public IEnumerator HoverOnly_NeverOpensClosedShop()
        {
            // #559: 마우스를 올리기만 해서는 열리지 않는다. 실제 포인터 Enter 이벤트(QuickBuyHoverArea)로 확인한다.
            Call(controller,"Close");
            yield return null;
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False);
            var hud=(Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            var areas=hud.GetComponentsInChildren(Find("UI.QuickBuyHoverArea"),true);
            Assert.That(areas.Length,Is.GreaterThanOrEqualTo(2),"아이템 영역과 구매 핸들에 호버 영역이 있다.");
            foreach(var area in areas)
            {
                ExecuteEvents.Execute(area.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
                yield return null;
                yield return new WaitForSecondsRealtime(.3f);
                Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,area.name+" 위에 올리기만 해서는 열리지 않는다.");
                Assert.That((bool)Call(flow,"IsPausedFor",Enum.Parse(Find("Core.PauseReason"),"Shop")),Is.False,"정지도 걸리지 않는다.");
                Assert.That(Time.timeScale,Is.EqualTo(1));
                ExecuteEvents.Execute(area.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerExitHandler);
            }
        }
        [UnityTest] public IEnumerator HandleClick_OpensClosedShop_ByPointerClick()
        {
            Call(controller,"Close");
            yield return null;
            var handle=Field<Button>(view,"openHandle");
            Assert.That(handle.interactable,Is.True,"플레이 중 핸들은 누를 수 있다.");
            ExecuteEvents.Execute(handle.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"핸들을 클릭하면 열린다.");
            Assert.That(Time.timeScale,Is.Zero);
        }
        [UnityTest] public IEnumerator HoverWhileOpen_StillClosesWhenPointerLeaves()
        {
            // 이미 열린 상점을 포인터가 벗어나면 닫히는 기존 동작은 유지한다.
            var hud=(Component)Object.FindFirstObjectByType(Find("UI.HUDController"));
            var handleArea=hud.GetComponentsInChildren(Find("UI.QuickBuyHoverArea"),true).First(a=>a.name=="ShopButton");
            ExecuteEvents.Execute(handleArea.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(handleArea.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(.35f);
            yield return null;
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False);
        }
        [UnityTest] public IEnumerator ClosedShop_DoesNotOpenFromOtherKeys()
        {
            // 상점 키(기본 P, #619·#633) 말고 흔한 키를 눌러도 상점이 열리지 않는다.
            Call(controller,"Close");
            yield return null;
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("ShopKeyTestKB");
            try
            {
                var K = typeof(UnityEngine.InputSystem.Key);
                var keys = new[] { "B", "S", "I", "Tab", "Enter", "Space", "E", "Q", "F", "M", "O", "Digit1", "Digit7", "F1", "Numpad1" };
                foreach (var name in keys)
                {
                    var key = (UnityEngine.InputSystem.Key)Enum.Parse(K, name);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                    yield return null;
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                    yield return null;
                    Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,name+" 키로 상점이 열리면 안 된다.");
                }
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }
        [UnityTest] public IEnumerator ShopKey_OpensAndClosesTheShop()
        {
            Call(controller,"Close");
            yield return null;
            yield return PressKeys(UnityEngine.InputSystem.Key.P);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"P로 연다.");
            Assert.That(Time.timeScale,Is.Zero);
            Assert.That(EventSystem.current.currentSelectedGameObject,Is.Null,"Space·Enter에 닫기 버튼이 눌리지 않게 선택을 비운다.");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"키로 연 상점은 마우스가 올라가 있지 않아도 저절로 닫히지 않는다.");
            yield return PressKeys(UnityEngine.InputSystem.Key.P);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"P를 다시 누르면 닫는다.");
            Assert.That(Prop<bool>(flow,"IsPlaying"),Is.True);
        }
        [UnityTest] public IEnumerator ShopKey_DoesNothingUnderThePauseMenu()
        {
            var menu=Enum.Parse(Find("Core.PauseReason"),"Menu");
            Call(controller,"Close");
            yield return null;
            Assert.That(Call(flow,"Pause",menu),Is.EqualTo(true));
            yield return PressKeys(UnityEngine.InputSystem.Key.P);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"메뉴 정지 중에는 열지 않는다.");
            Call(flow,"Resume",menu);
            yield return null;
            Call(view,"Open");
            Assert.That(Call(flow,"Pause",menu),Is.EqualTo(true));
            yield return PressKeys(UnityEngine.InputSystem.Key.P);
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.True,"메뉴가 위에 있으면 아래 상점은 그대로 둔다(ESC와 같은 규칙).");
            Call(flow,"Resume",menu);
        }
        [Test] public void ShopKey_UsesTheActionsAssetThatSettingsRebinds()
        {
            var input=Object.FindFirstObjectByType(Find("Player.ShopKeyInput")) as Component;
            Assert.That(input,Is.Not.Null,"Main에 ShopKeyInput이 연결되어야 한다.");
            var reference=Field<UnityEngine.InputSystem.InputActionReference>(input,"shopAction");
            Assert.That(reference.action.name,Is.EqualTo("Shop"));
            var settings=Object.FindFirstObjectByType(Find("UI.SettingsView"),FindObjectsInactive.Include) as Component;
            Assert.That(reference.action.actionMap.asset,Is.SameAs(Field<UnityEngine.InputSystem.InputActionAsset>(settings,"inputActions")));
            Assert.That(Field<Array>(settings,"keyRows").Length,Is.EqualTo(6),"설정 화면에 상점 키 줄이 있다.");
            Assert.That(settings.GetComponentsInChildren<Text>(true).Single(t=>t.name=="KeyLabel_5").text,Is.EqualTo("상점 열기"));
        }
        static IEnumerator PressKeys(UnityEngine.InputSystem.Key key)
        {
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>("ShopKeyTestKB");
            try
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }
        [UnityTest] public IEnumerator SoundHooks_ReportOpenHoverAndSuccessfulPurchaseOnly()
        {
            Call(controller,"Close");
            yield return null;
            var opened=0; var hovered=new System.Collections.Generic.List<string>(); var bought=new System.Collections.Generic.List<string>();
            Subscribe("Opened",(Action)(()=>opened++));
            Subscribe("ProductHovered",(Action<string>)(id=>hovered.Add(id)));
            Subscribe("Purchased",(Action<string>)(id=>bought.Add(id)));

            Field<Button>(view,"openHandle").onClick.Invoke();
            yield return null; yield return null;
            Assert.That(opened,Is.EqualTo(1),"열릴 때 한 번.");

            var tile=((Component)view).GetComponentsInChildren(Find("UI.QuickBuyHoverArea"),true)
                .Concat(Object.FindObjectsByType(Find("UI.QuickBuyHoverArea"),FindObjectsInactive.Include,FindObjectsSortMode.None).Cast<Component>())
                .First(a=>Field<string>(a,"productId")==ShopProductIds.Shield);
            ExecuteEvents.Execute(tile.gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerEnterHandler);
            Assert.That(hovered,Is.EqualTo(new[]{ShopProductIds.Shield}),"상품에 커서를 올릴 때.");

            Field<Button>(view,"buyButton").onClick.Invoke();
            Assert.That(bought,Is.EqualTo(new[]{ShopProductIds.Shield}),"구매에 성공할 때.");
            wallet.TrySpend(wallet.Balance);
            Call(view,"PurchaseSelected");
            Assert.That(bought.Count,Is.EqualTo(1),"실패한 구매는 알리지 않는다.");
        }
        void Subscribe(string name, Delegate handler)
        {
            var hook=view.GetType().GetEvent(name);
            Assert.That(hook,Is.Not.Null,"QuickBuyShopView."+name+" 호출 지점이 있어야 한다.");
            hook.AddEventHandler(view,handler);
        }
        [UnityTest] public IEnumerator HandleClick_DuringMenuPause_DoesNotOpen()
        {
            // 일시정지(Pause 메뉴) 중에는 클릭해도 열리지 않는다(AD-SH01).
            Call(controller,"Close");
            yield return null;
            var menu=Enum.Parse(Find("Core.PauseReason"),"Menu");
            Assert.That(Call(flow,"Pause",menu),Is.EqualTo(true));
            Call(view,"EnterArea",3);
            Call(view,"Open");
            Assert.That(Prop<bool>(controller,"IsOpen"),Is.False,"메뉴 정지 중에는 클릭해도 열리지 않는다.");
            Call(flow,"Resume",menu);
        }
        static void MoveMouse(UnityEngine.InputSystem.Mouse mouse, Vector2 position)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = position });
            UnityEngine.InputSystem.InputSystem.Update();
        }
    }
}
