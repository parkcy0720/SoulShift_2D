using System;
using System.Linq;
using SoulShift.Core;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;
using Object = UnityEngine.Object;

namespace SoulShift.UI.EditorTools
{
    /// <summary>#488 승인된 QuickBuy v2 배치를 Prefab과 Main에 적용한다.</summary>
    public static class QuickBuyShopBuilder
    {
        const string ShopPath = "Assets/_Project/Prefabs/UI/InGameShopPanel.prefab";
        const string HudPath = "Assets/_Project/Prefabs/UI/HUD.prefab";
        const string ShopArt = "Assets/_Project/Art/UI/Shop_BlackSilver_v1/";
        const string HudArt = "Assets/_Project/Art/UI/HUD_BlackSilver_v1/";
        static readonly (string id,string icon,string label)[] Products =
        {
            (ShopProductIds.HealthPotion,"HealthPotion","포션"), (ShopProductIds.Teleport,"Teleport","이동"),
            (ShopProductIds.MaxHealthUp,"MaxHealth","최대 HP"), (ShopProductIds.Shield,"Shield","쉴드"),
            (ShopProductIds.Meteor,"Meteor","메테오"), (ShopProductIds.Freeze,"Freeze","얼리기"),
            (ShopProductIds.ResurrectionTicket,"RevivalTicket","부활권")
        };
        static Sprite Sprite(string path) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault()
            ?? throw new InvalidOperationException("상점 에셋 누락: " + path);
        static RectTransform Rect(string name, Transform parent,float x,float y,float w,float h)
        {
            var rect = CreateRect(name,parent);
            Place(rect,new Vector2(0,1),new Vector2(x,-y),new Vector2(w,h));
            return rect;
        }
        static Image Image(string name,Transform parent,float x,float y,float w,float h,Sprite sprite = null,bool hit = false)
        {
            var image = Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = hit;
            return image;
        }
        static Text Label(string name,Transform parent,string value,float x,float y,float w,float h,int size)
        {
            var text = CreateShadowText(name,parent,value,LoadPixelFont(NameFontPath),size,TextAnchor.MiddleLeft,new Color(.9f,.92f,.95f));
            Place(text.rectTransform,new Vector2(0,1),new Vector2(x,-y),new Vector2(w,h));
            text.horizontalOverflow=HorizontalWrapMode.Wrap;
            text.verticalOverflow=VerticalWrapMode.Truncate;
            return text;
        }
        static Button Button(Image image)
        {
            var button=image.gameObject.AddComponent<Button>(); button.targetGraphic=image;
            button.navigation=new Navigation { mode=Navigation.Mode.None }; return button;
        }
        static void Hover(GameObject owner,QuickBuyShopView view,int area,string product = "")
        {
            var hover=owner.GetComponent<QuickBuyHoverArea>() ?? owner.AddComponent<QuickBuyHoverArea>();
            SetSerialized(hover,"view",view);
            var so=new SerializedObject(hover); so.FindProperty("areaId").intValue=area;
            so.FindProperty("productId").stringValue=product; so.ApplyModifiedPropertiesWithoutUndo();
        }
        public static void ApplyLayout(GameObject root)
        {
            var controller=root.GetComponent<InGameShopController>() ?? root.AddComponent<InGameShopController>();
            var view=root.GetComponent<QuickBuyShopView>() ?? root.AddComponent<QuickBuyShopView>();
            // 이전 닫기 버튼의 참조와 Prefab 내부 ID를 유지한다.
            var close=root.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name=="ShopCloseButton");
            if(close!=null) close.transform.SetParent(null,false);
            foreach(var child in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            var oldCursor=root.GetComponent<MenuCursor>(); if(oldCursor!=null) Object.DestroyImmediate(oldCursor);
            var background=root.GetComponent<Image>(); if(background!=null){background.enabled=false;background.raycastTarget=false;}
            var flyout=Rect("QuickBuyFlyout",root.transform,0,114,248,188);
            Place(flyout,new Vector2(1,1),new Vector2(-8,-114),new Vector2(248,188));
            var hit=flyout.gameObject.AddComponent<Image>(); hit.color=Color.clear; hit.raycastTarget=true;
            Hover(flyout.gameObject,view,2);
            var detail=Image("DetailCard",flyout,0,0,248,108,Sprite(ShopArt+"SoulUI_ShopBS_Panel_v1.png"),true);
            var icon=Image("DetailIcon",detail.transform,13,11,18,18);
            var name=Label("ProductName",detail.transform,"체력 포션",38,10,137,18,11);
            var kind=Label("Kind",detail.transform,"",174,13,49,10,7); kind.alignment=TextAnchor.MiddleRight;
            var description=Label("Description",detail.transform,"",13,34,222,30,9);
            var stock=Label("Stock",detail.transform,"",13,64,222,12,8);
            var reason=Label("Reason",detail.transform,"",13,78,106,21,7);
            var coinIcon=Sprite("Assets/_Project/Art/UI/GameScreens/SoulUI_ResultIcon_Coins_v1.png");
            Image("CoinIcon",detail.transform,123,86,10,10,coinIcon);
            var price=Label("Price",detail.transform,"",135,82,34,18,9); price.alignment=TextAnchor.MiddleRight;
            var buy=Button(Image("BuyButton",detail.transform,174,82,63,18,Sprite(ShopArt+"SoulUI_ShopBS_BuyButton_v1.png"),true));
            var buyText=Label("Label",buy.transform,"구매",2,0,59,18,9); buyText.alignment=TextAnchor.MiddleCenter;
            if(close==null) close=Button(Image("ShopCloseButton",detail.transform,228,9,12,14,null,true));
            close.transform.SetParent(detail.transform,false);
            Place((RectTransform)close.transform,new Vector2(0,1),new Vector2(228,-9),new Vector2(12,14));
            close.transition=Selectable.Transition.ColorTint;
            var closeImage=close.GetComponent<Image>(); closeImage.sprite=null; closeImage.color=Color.clear;
            close.targetGraphic=closeImage; close.navigation=new Navigation { mode=Navigation.Mode.None };
            foreach(var child in close.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            var closeText=Label("Label",close.transform,"×",0,0,12,14,10);closeText.alignment=TextAnchor.MiddleCenter;
            var row=Image("ProductList",flyout,0,112,248,60,Sprite(HudArt+"SoulUI_BS_Panel_9Slice.png"),true);
            row.type=UnityEngine.UI.Image.Type.Sliced;
            Label("Title",row.transform,"아이템 구매",9,4,90,11,7);
            var coins=Label("Coins",row.transform,"",105,4,134,11,7); coins.alignment=TextAnchor.MiddleRight;
            var serialized=new SerializedObject(view);
            var tiles=serialized.FindProperty("products"); tiles.arraySize=Products.Length;
            for(var i=0;i<Products.Length;i++)
            {
                var data=Products[i];
                var tile=Button(Image("Product_"+data.icon,row.transform,10+i*33,18,31,36,Sprite(HudArt+"SoulUI_BS_ItemSlot_Empty.png"),true));
                tile.GetComponent<Image>().type=UnityEngine.UI.Image.Type.Sliced;
                var fallback=Sprite($"Assets/_Project/Art/UI/HUD_v2/SoulUI_ItemIcon_{data.icon}_Large_v1.png");
                var tileIcon=Image("Icon",tile.transform,6,4,19,19,fallback);
                var label=Label("Label",tile.transform,data.label,0,24,31,10,6); label.alignment=TextAnchor.MiddleCenter;
                var blocked=Label("Blocked",tile.transform,"×",23,0,7,9,7); blocked.color=new Color(.95f,.65f,.6f);
                Hover(tile.gameObject,view,0,data.id);
                var element=tiles.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("productId").stringValue=data.id;
                element.FindPropertyRelative("button").objectReferenceValue=tile;
                element.FindPropertyRelative("icon").objectReferenceValue=tileIcon;
                element.FindPropertyRelative("fallbackIcon").objectReferenceValue=fallback;
                element.FindPropertyRelative("blockedMark").objectReferenceValue=blocked;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var arrow=Image("Arrow",flyout,49,169,7,7,Sprite(HudArt+"SoulUI_BS_Panel_9Slice.png"));
            arrow.rectTransform.localRotation=Quaternion.Euler(0,0,45); arrow.transform.SetSiblingIndex(0);
            SetSerialized(view,"controller",controller); SetSerialized(view,"flyout",flyout);
            SetSerialized(view,"buyButton",buy); SetSerialized(view,"detailIcon",icon);
            SetSerialized(view,"nameText",name); SetSerialized(view,"kindText",kind);
            SetSerialized(view,"descriptionText",description); SetSerialized(view,"stockText",stock);
            SetSerialized(view,"reasonText",reason); SetSerialized(view,"priceText",price);
            SetSerialized(view,"coinsText",coins); SetSerialized(view,"buyText",buyText);
            SetSerialized(controller,"panel",root.GetComponent<UIPanel>());
            SetSerialized(controller,"closeButton",close);
        }
        static void ApplyHud(GameObject hud)
        {
            var bottom=hud.transform.Find("BottomPanel");
            if(bottom==null) throw new InvalidOperationException("HUD BottomPanel 누락");
            var handle=bottom.Find("QuickBuyHandle")?.GetComponent<Button>();
            if(handle==null)
            {
                handle=Button(Image("QuickBuyHandle",bottom,246,0,67,14,Sprite(HudArt+"SoulUI_BS_Panel_9Slice.png"),true));
                handle.GetComponent<Image>().type=UnityEngine.UI.Image.Type.Sliced;
                var text=Label("Label",handle.transform,"구매 ▴",0,0,67,14,8);text.alignment=TextAnchor.MiddleCenter;
            }
            // ItemSlots 자체는 하단 판 전체를 덮는다. 실제 아이템 여섯 칸만 별도 hit 영역으로 둔다.
            var slots=bottom.Find("ItemSlots");
            var oldHover=slots.GetComponent<QuickBuyHoverArea>(); if(oldHover!=null) Object.DestroyImmediate(oldHover);
            var oldHit=slots.GetComponent<Image>(); if(oldHit!=null && oldHit.color.a==0) Object.DestroyImmediate(oldHit);
            var area=bottom.Find("QuickBuyItemArea")?.GetComponent<Image>();
            if(area==null) area=Image("QuickBuyItemArea",bottom,246,14,70,56,null,true);
            area.color=Color.clear;
            Hover(area.gameObject,null,1);
            Hover(handle.gameObject,null,3);
            handle.transform.SetAsLastSibling();
        }
        public static void ConnectScene()
        {
            var controller=Object.FindFirstObjectByType<InGameShopController>(FindObjectsInactive.Include);
            var hud=Object.FindFirstObjectByType<HUDController>(FindObjectsInactive.Include);
            if(controller==null || hud==null) return;
            var view=controller.GetComponent<QuickBuyShopView>();
            if(view==null) return;
            ApplyHud(hud.gameObject);
            SetSerialized(view,"gameFlow",Object.FindFirstObjectByType<GameFlow>());
            SetSerialized(view,"inventory",Object.FindFirstObjectByType<ShopInventory>());
            SetSerialized(view,"wallet",Object.FindFirstObjectByType<CoinWallet>());
            SetSerialized(view,"openHandle",hud.transform.Find("BottomPanel/QuickBuyHandle").GetComponent<Button>());
            foreach(var hover in hud.GetComponentsInChildren<QuickBuyHoverArea>(true)) SetSerialized(hover,"view",view);
        }
        [MenuItem("Tools/SoulShift/Main/Apply Quick Buy Shop To Main",priority=8)]
        public static void ApplyToMain()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Play 종료 후 적용하세요.");
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            using(var scope=new PrefabUtility.EditPrefabContentsScope(ShopPath)) ApplyLayout(scope.prefabContentsRoot);
            using(var scope=new PrefabUtility.EditPrefabContentsScope(HudPath)) ApplyHud(scope.prefabContentsRoot);
            var scene=EditorSceneManager.OpenScene("Assets/Scenes/Main.unity",OpenSceneMode.Single);
            ConnectScene();
            if(!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Main 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[QuickBuy] 승인된 빠른 구매 UI를 Main에 연결했습니다.");
        }
    }
}
