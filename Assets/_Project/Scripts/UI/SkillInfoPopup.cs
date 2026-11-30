using SoulShift.Core;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 보유 스킬 정보 보기(#634, 회의 [26]). HUD 스킬 칸 아이콘을 클릭하면 이름·레벨·현재 효과 설명을 작은 창으로 보여 준다.
    /// 같은 아이콘을 다시 누르거나 창 밖을 누르면 닫는다. 게임을 멈추지 않는 보기 전용 창이다.
    /// 프리팹을 바꾸지 않도록 HUDController가 자기 루트에 붙이며(Attach), 창 그림은 코드로 만든다.
    /// 일시정지·화면 전환·재시작(RunReset)·스킬 변화 때는 남지 않고 닫히거나 내용을 맞춘다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillInfoPopup : MonoBehaviour
    {
        private static readonly Color PanelColor = new Color(0.04f, 0.07f, 0.1f, 0.94f);
        private static readonly Color NameColor = Color.white;
        private static readonly Color LevelColor = new Color(0.45f, 0.95f, 0.9f, 1f);
        private static readonly Color DescriptionColor = new Color(0.78f, 0.86f, 0.9f, 1f);
        private const float PopupWidth = 150f;
        private const float Padding = 6f;
        private const float Gap = 4f;

        private GameFlow gameFlow;
        private SkillInventory inventory;
        private Image[] slotIcons = System.Array.Empty<Image>();
        private Font font;
        private RectTransform popup;
        private Image iconImage;
        private Text nameText;
        private Text levelText;
        private Text descriptionText;
        private int shownSlot = -1;
        private string shownSkillId;
        private bool bound;

        /// <summary>창이 열려 있는지.</summary>
        public bool IsOpen => popup != null && popup.gameObject.activeSelf;

        /// <summary>지금 보여 주는 스킬 칸(없으면 -1).</summary>
        public int ShownSlot => IsOpen ? shownSlot : -1;

        public string NameLabel => nameText != null ? nameText.text : string.Empty;
        public string LevelLabel => levelText != null ? levelText.text : string.Empty;
        public string DescriptionLabel => descriptionText != null ? descriptionText.text : string.Empty;

        /// <summary>root에 붙이고 아이콘 클릭을 연결한다. 이미 있으면 다시 연결만 한다.</summary>
        public static SkillInfoPopup Attach(GameObject root, GameFlow gameFlow, SkillInventory inventory,
            Image[] slotIcons, Font font)
        {
            if (root == null || gameFlow == null || inventory == null || slotIcons == null || slotIcons.Length == 0) return null;
            var component = root.GetComponent<SkillInfoPopup>();
            if (component == null) component = root.AddComponent<SkillInfoPopup>();
            component.Bind(gameFlow, inventory, slotIcons, font);
            return component;
        }

        private void Bind(GameFlow flow, SkillInventory skills, Image[] icons, Font textFont)
        {
            Unbind();
            gameFlow = flow;
            inventory = skills;
            slotIcons = icons;
            font = textFont != null ? textFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            for (var index = 0; index < slotIcons.Length; index++)
            {
                var icon = slotIcons[index];
                if (icon == null) continue;
                // 아이콘 이미지는 비어 있으면 꺼져 있어(enabled=false) 레이캐스트에 잡히지 않는다. 보유 칸만 클릭된다.
                icon.raycastTarget = true;
                var relay = icon.GetComponent<SlotClickRelay>();
                if (relay == null) relay = icon.gameObject.AddComponent<SlotClickRelay>();
                relay.Set(this, index);
            }

            inventory.Changed += OnInventoryChanged;
            gameFlow.StateChanged += OnStateChanged;
            gameFlow.RunResetRequested += Close;
            bound = true;
        }

        private void Unbind()
        {
            if (!bound) return;
            bound = false;
            if (inventory != null) inventory.Changed -= OnInventoryChanged;
            if (gameFlow != null)
            {
                gameFlow.StateChanged -= OnStateChanged;
                gameFlow.RunResetRequested -= Close;
            }
        }

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            Unbind();
            if (popup != null) Destroy(popup.gameObject);
        }

        private void Update()
        {
            if (!IsOpen) return;

            // 다른 화면(일시정지 메뉴·선택창·상점)이 위에 뜨면 남기지 않는다. 상태 변화 이벤트가 없는 Pause 사유도 여기서 닫는다.
            if (gameFlow == null || gameFlow.State != GameState.Play)
            {
                Close();
                return;
            }

            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && !IsPointerOnPopupOrSlot(mouse.position.ReadValue()))
            {
                Close();
            }
        }

        /// <summary>스킬 칸을 눌렀을 때. 같은 칸이 열려 있으면 닫고, 아니면 그 칸의 정보를 연다.</summary>
        public void Toggle(int slotIndex)
        {
            if (IsOpen && shownSlot == slotIndex)
            {
                Close();
                return;
            }

            Show(slotIndex);
        }

        /// <summary>그 칸의 스킬 정보를 연다. 빈 칸이거나 지금 열 수 없는 때는 열지 않는다.</summary>
        public bool Show(int slotIndex)
        {
            if (gameFlow == null || inventory == null || gameFlow.State != GameState.Play
                || !inventory.TryGetSlot(slotIndex, out var slot) || slot.IsEmpty)
            {
                return false;
            }

            EnsurePopup();
            shownSlot = slotIndex;
            shownSkillId = slot.Definition.Id;
            Fill(slot);
            popup.gameObject.SetActive(true);
            Place(slotIndex);
            return true;
        }

        public void Close()
        {
            shownSlot = -1;
            shownSkillId = null;
            if (popup != null) popup.gameObject.SetActive(false);
        }

        private void OnInventoryChanged()
        {
            if (!IsOpen) return;
            // 그 칸의 스킬이 사라지거나 다른 스킬로 바뀌면 닫는다. 같은 스킬의 레벨만 바뀌면 내용을 맞춘다.
            if (inventory.TryGetSlot(shownSlot, out var slot) && !slot.IsEmpty
                && string.Equals(slot.Definition.Id, shownSkillId, System.StringComparison.Ordinal))
            {
                Fill(slot);
                Place(shownSlot);
            }
            else
            {
                Close();
            }
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play) Close();
        }

        private void Fill(SkillSlot slot)
        {
            var definition = slot.Definition;
            iconImage.sprite = definition.Icon;
            iconImage.enabled = definition.Icon != null;
            nameText.text = definition.DisplayName;
            levelText.text = $"Lv.{slot.Level} / {SkillDefinition.MaxLevel}";
            descriptionText.text = SkillSelectionRules.Description(definition, slot.Level);
            Resize();
        }

        private void Resize()
        {
            var textWidth = PopupWidth - Padding * 2f;
            descriptionText.rectTransform.sizeDelta = new Vector2(textWidth, Mathf.Max(10f, descriptionText.preferredHeight));
            var height = Padding + 18f + Gap + descriptionText.rectTransform.sizeDelta.y + Padding;
            popup.sizeDelta = new Vector2(PopupWidth, height);
            descriptionText.rectTransform.anchoredPosition = new Vector2(Padding, -(Padding + 18f + Gap));
        }

        // 아이콘 위쪽에 놓고, 화면 위로 넘치면 아래쪽에 놓는다. 좌우는 화면 안으로 맞춘다.
        private void Place(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= slotIcons.Length || slotIcons[slotIndex] == null) return;
            var icon = slotIcons[slotIndex].rectTransform;
            var canvas = GetComponentInParent<Canvas>();
            var canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (canvasRect == null) return;

            var iconCorners = new Vector3[4];
            icon.GetWorldCorners(iconCorners);
            var canvasCorners = new Vector3[4];
            canvasRect.GetWorldCorners(canvasCorners);

            Canvas.ForceUpdateCanvases();
            var scale = popup.lossyScale;
            var worldSize = new Vector2(popup.rect.width * scale.x, popup.rect.height * scale.y);
            var topCenter = (iconCorners[1] + iconCorners[2]) * 0.5f;
            var bottomCenter = (iconCorners[0] + iconCorners[3]) * 0.5f;
            var margin = Gap * scale.y;

            // pivot (0.5, 0): 아이콘 위. 넘치면 pivot (0.5, 1): 아이콘 아래.
            var above = topCenter.y + margin + worldSize.y <= canvasCorners[1].y;
            popup.pivot = above ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 1f);
            var x = Mathf.Clamp(topCenter.x, canvasCorners[0].x + worldSize.x * 0.5f, canvasCorners[2].x - worldSize.x * 0.5f);
            var y = above ? topCenter.y + margin : bottomCenter.y - margin;
            popup.position = new Vector3(x, y, icon.position.z);
        }

        private bool IsPointerOnPopupOrSlot(Vector2 screenPoint)
        {
            var camera = GetComponentInParent<Canvas>() is Canvas canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.rootCanvas.worldCamera
                : null;
            if (RectTransformUtility.RectangleContainsScreenPoint(popup, screenPoint, camera)) return true;
            foreach (var icon in slotIcons)
            {
                if (icon != null && RectTransformUtility.RectangleContainsScreenPoint(icon.rectTransform, screenPoint, camera)) return true;
            }

            return false;
        }

        private void EnsurePopup()
        {
            if (popup != null) return;

            var go = new GameObject("SkillInfoPopup", typeof(RectTransform), typeof(Image));
            popup = (RectTransform)go.transform;
            popup.SetParent(transform, false);
            popup.anchorMin = popup.anchorMax = new Vector2(0.5f, 0.5f);
            var background = go.GetComponent<Image>();
            background.color = PanelColor;
            background.raycastTarget = true;

            iconImage = NewChild<Image>("Icon", popup);
            iconImage.raycastTarget = false;
            iconImage.preserveAspect = true;
            Anchor(iconImage.rectTransform, Padding, -Padding, 16f, 16f);
            nameText = NewText("Name", Padding + 20f, -Padding, PopupWidth - Padding * 2f - 20f, 9f, NameColor);
            levelText = NewText("Level", Padding + 20f, -Padding - 9f, PopupWidth - Padding * 2f - 20f, 9f, LevelColor);
            descriptionText = NewText("Description", Padding, -(Padding + 18f + Gap), PopupWidth - Padding * 2f, 10f, DescriptionColor);
            descriptionText.alignment = TextAnchor.UpperLeft;
            descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
            descriptionText.verticalOverflow = VerticalWrapMode.Overflow;
            go.SetActive(false);
        }

        private Text NewText(string name, float x, float y, float width, float height, Color color)
        {
            var text = NewChild<Text>(name, popup);
            text.font = font;
            text.fontSize = 8;
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            Anchor(text.rectTransform, x, y, width, height);
            return text;
        }

        private static T NewChild<T>(string name, Transform parent) where T : Graphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false);
            return go.GetComponent<T>();
        }

        private static void Anchor(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        /// <summary>스킬 칸 아이콘의 클릭을 SkillInfoPopup에 넘긴다.</summary>
        private sealed class SlotClickRelay : MonoBehaviour, IPointerClickHandler
        {
            private SkillInfoPopup owner;
            private int slotIndex;

            public void Set(SkillInfoPopup popupOwner, int index)
            {
                owner = popupOwner;
                slotIndex = index;
            }

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left && owner != null) owner.Toggle(slotIndex);
            }
        }
    }
}
