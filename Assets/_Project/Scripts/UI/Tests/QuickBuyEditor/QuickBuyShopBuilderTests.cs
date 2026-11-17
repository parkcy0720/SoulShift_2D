using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace SoulShift.UI.Tests
{
    public sealed class QuickBuyShopBuilderTests
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static Type Type(string name,string assembly="Assembly-CSharp") => System.Type.GetType("SoulShift."+name+", "+assembly,true);
        static Object Field(Component owner,string name) => (Object)owner.GetType().GetField(name,Flags).GetValue(owner);
        [Test] public void ExistingShopCreationPath_ReconnectsQuickBuyDataAndHud()
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            try
            {
                var flow=new GameObject("Flow").AddComponent(Type("Core.GameFlow"));
                var owner=new GameObject("Inventory");var wallet=owner.AddComponent<CoinWallet>();
                var inventory=owner.AddComponent<ShopInventory>();
                var hud=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/HUD.prefab"));
                var builder=Type("UI.EditorTools.GameScreenBuilder","Assembly-CSharp-Editor");
                var shop=(GameObject)builder.GetMethod("BuildInGameShopPanel").Invoke(null,new object[]{null});
                builder.GetMethod("ConnectInGameShop").Invoke(null,new object[]{shop,hud.GetComponentsInChildren<Button>(true).First(b=>b.name=="ShopButton"),flow,null,null});
                var view=shop.GetComponent(Type("UI.QuickBuyShopView"));
                Assert.That(Field(view,"inventory"),Is.SameAs(inventory));
                Assert.That(Field(view,"wallet"),Is.SameAs(wallet));
                Assert.That(Field(view,"gameFlow"),Is.SameAs(flow));
                Assert.That(Field(view,"openHandle"),Is.Not.Null);
                foreach(var hover in hud.GetComponentsInChildren(Type("UI.QuickBuyHoverArea"),true)) Assert.That(Field(hover,"view"),Is.SameAs(view));
            }
            finally { if(previous.Any(s=>s.isLoaded) && previous.Any(s=>s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(previous); else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single); }
        }
    }
}
