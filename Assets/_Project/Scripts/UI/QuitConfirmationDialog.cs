using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>타이틀 종료 확인. 기존 화면 위에 그리며 취소를 기본 선택으로 둔다.</summary>
    public sealed class QuitConfirmationDialog : MonoBehaviour
    {
        private const string Art = "UI/QuitConfirmation/SoulUI_Quit";
        private UIPanel panel;
        private Button cancelButton;
        private CanvasGroup blockedMenu;
        private GameObject returnSelection;
        private bool menuWasInteractable;
        private Action confirmed;
        public bool IsOpen { get; private set; }

        public static QuitConfirmationDialog Create(Transform parent)
        {
            var root = Rect("QuitConfirmation", parent, Vector2.zero, Vector2.zero);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
            root.gameObject.AddComponent<GraphicRaycaster>();
            root.gameObject.AddComponent<Image>().color = new Color32(3, 8, 17, 176);
            var view = root.gameObject.AddComponent<QuitConfirmationDialog>();
            view.panel = root.gameObject.AddComponent<UIPanel>();
            view.panel.SetVisible(false);

            // 640×360 UI 좌표의 2px가 가상 캔버스의 1도트다.
            var window = Rect("Window", root, Vector2.zero, new Vector2(360, 160));
            AddArt(window, "Panel_9Slice", true);
            Label("Title", window, "Title", new Vector2(0, 53));
            Label("Question", window, "Question", new Vector2(0, 14));
            var yes = AddButton("Confirm", window, "Yes", new Vector2(-80, -36));
            view.cancelButton = AddButton("Cancel", window, "No", new Vector2(80, -36));
            yes.onClick.AddListener(view.Confirm);
            view.cancelButton.onClick.AddListener(view.Cancel);
            var yesNav = yes.navigation;
            yesNav.mode = Navigation.Mode.Explicit;
            yesNav.selectOnRight = view.cancelButton;
            yes.navigation = yesNav;
            var noNav = view.cancelButton.navigation;
            noNav.mode = Navigation.Mode.Explicit;
            noNav.selectOnLeft = yes;
            view.cancelButton.navigation = noNav;
            return view;
        }

        public void Open(CanvasGroup menu, GameObject selection, Action onConfirmed)
        {
            if (IsOpen) return;
            blockedMenu = menu;
            menuWasInteractable = menu != null && menu.interactable;
            returnSelection = selection;
            confirmed = onConfirmed;
            IsOpen = true;
            if (menu != null) menu.interactable = false;
            panel.SetVisible(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cancelButton.gameObject);
        }

        public void Cancel() => Close();

        private void Confirm()
        {
            if (!IsOpen) return;
            var callback = confirmed;
            Close();
            callback?.Invoke();
        }

        private void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            confirmed = null;
            if (panel != null) panel.SetVisible(false);
            if (blockedMenu != null) blockedMenu.interactable = menuWasInteractable;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(returnSelection != null && returnSelection.activeInHierarchy ? returnSelection : null);
            blockedMenu = null;
            returnSelection = null;
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Cancel();
                return;
            }
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (EventSystem.current != null && (selected == null || !selected.transform.IsChildOf(transform)))
                EventSystem.current.SetSelectedGameObject(cancelButton.gameObject);
        }

        private void OnDisable() => Close();

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static Image AddArt(RectTransform rect, string name, bool sliced = false)
        {
            var sprite = Resources.Load<Sprite>(Art + name + "_v3");
            if (sprite == null) throw new InvalidOperationException("종료 확인 에셋 누락: " + name);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 100f / 32f / 2f;
            return image;
        }

        private static void Label(string name, Transform parent, string key, Vector2 position)
        {
            var rect = Rect(name, parent, position, Vector2.zero);
            var image = AddArt(rect, "Label_" + key);
            rect.sizeDelta = image.sprite.rect.size * 2f;
            image.raycastTarget = false;
        }

        private static Button AddButton(string name, Transform parent, string key, Vector2 position)
        {
            var rect = Rect(name, parent, position, new Vector2(128, 40));
            var image = AddArt(rect, "Button_Normal_9Slice", true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            var states = button.spriteState;
            states.highlightedSprite = states.selectedSprite = Resources.Load<Sprite>(Art + "Button_Selected_9Slice_v3");
            states.pressedSprite = Resources.Load<Sprite>(Art + "Button_Pressed_9Slice_v3");
            button.spriteState = states;
            Label("Label", rect, key, Vector2.zero);
            return button;
        }
    }
}
