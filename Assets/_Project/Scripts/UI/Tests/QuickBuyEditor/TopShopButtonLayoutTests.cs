using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace SoulShift.UI.Tests
{
    public sealed class TopShopButtonLayoutTests
    {
        [Test] public void Hud_HasOneUpperShopButton_AndKeepsInventoryWithoutBottomHandle()
        {
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/HUD.prefab");
            var button=hud.GetComponentsInChildren<Button>(true).Single(b=>b.name=="ShopButton");
            Assert.That(button.transform.parent,Is.SameAs(hud.transform));
            var rect=(RectTransform)button.transform;
            Assert.That(rect.anchorMin,Is.EqualTo(Vector2.one));
            Assert.That(rect.anchoredPosition,Is.EqualTo(new Vector2(-8,-36)));
            Assert.That(rect.sizeDelta,Is.EqualTo(new Vector2(56,18)));
            Assert.That(AssetDatabase.GetAssetPath(button.image.sprite),Does.Contain("Shop_TopButton_v1/"));
            Assert.That(hud.transform.Find("BottomPanel/QuickBuyHandle"),Is.Null);
            Assert.That(hud.transform.Find("BottomPanel/ItemSlots").Cast<Transform>().Count(t=>t.name.StartsWith("Item_")),Is.EqualTo(6));
        }
        [Test] public void Flyout_OpensUnderUpperButton_AndKeepsProductBuyAction()
        {
            var shop=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/InGameShopPanel.prefab");
            var popup=(RectTransform)shop.transform.Find("QuickBuyFlyout");
            Assert.That(popup.anchoredPosition,Is.EqualTo(new Vector2(-8,-56)));
            Assert.That(popup.sizeDelta,Is.EqualTo(new Vector2(248,164)));
            Assert.That(popup.Find("DetailCard/BuyButton").GetComponent<Button>(),Is.Not.Null);
            Assert.That(popup.Find("ProductList").GetComponentsInChildren<Button>(true).Length,Is.EqualTo(7));
        }
    }
}
