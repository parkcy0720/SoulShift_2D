using System.Collections.Generic;
using System.Text.RegularExpressions;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// HUD 배경 투명도(#558). 설정(GameSettings.HudBackgroundTransparency)의 불투명도를 HUD 배경 판·칸 그림의 알파에만 곱한다.
    /// 글자·아이콘·게이지(채움 막대)는 건드리지 않아 선명하게 유지된다. 설정이 바뀌면 바로, 다시 켜질 때는 저장된 값으로 적용한다.
    /// 원래 알파는 처음 만났을 때 기억해 두고 그 값에 곱하므로 여러 번 적용해도 누적되지 않는다.
    /// Prefab을 바꾸지 않도록 HUDController·BossHealthHUD가 자기 루트에 붙인다(Attach).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HudBackgroundOpacity : MonoBehaviour
    {
        // 배경 판 이름. 아이콘(Icon)·막대(Fill, *Bar)·글자는 포함하지 않는다.
        private static readonly HashSet<string> PanelNames = new HashSet<string>
        {
            "BottomPanel", "PlayTimePanel", "KillCounter", "PlayerStatus", "RunTime", "QuickBuyHandle", "ShopButton", "Frame",
        };

        // 아이템 칸(Item_1~6)과 스킬 칸(Slot_00~09)의 틀. 안의 Icon은 제외한다.
        private static readonly Regex SlotName = new Regex(@"^(Item_\d+|Slot_\d+)$", RegexOptions.Compiled);

        private readonly Dictionary<Image, float> baseAlpha = new Dictionary<Image, float>();

        /// <summary>root에 붙이고 바로 적용한다. 이미 있으면 다시 적용만 한다.</summary>
        public static HudBackgroundOpacity Attach(GameObject root)
        {
            if (root == null) return null;
            var component = root.GetComponent<HudBackgroundOpacity>();
            if (component == null) component = root.AddComponent<HudBackgroundOpacity>();
            component.Refresh();
            return component;
        }

        /// <summary>이 이름의 이미지가 HUD 배경 판인지.</summary>
        public static bool IsBackground(string objectName) =>
            !string.IsNullOrEmpty(objectName) && (PanelNames.Contains(objectName) || SlotName.IsMatch(objectName));

        /// <summary>원래 알파에 불투명도를 곱한 값(0~1).</summary>
        public static float Scale(float originalAlpha, float opacity) => Mathf.Clamp01(originalAlpha) * Mathf.Clamp01(opacity);

        private void OnEnable()
        {
            GameSettings.Changed += Refresh;
            Refresh();
        }

        private void OnDisable() => GameSettings.Changed -= Refresh;

        /// <summary>HUD 배경 이미지에 지금 설정을 적용한다.</summary>
        public void Refresh()
        {
            var opacity = GameSettings.HudBackgroundOpacity;
            foreach (var image in GetComponentsInChildren<Image>(true))
            {
                if (image == null || !IsBackground(image.gameObject.name)) continue;
                if (!baseAlpha.TryGetValue(image, out var original))
                {
                    original = image.color.a;
                    baseAlpha[image] = original;
                }

                var color = image.color;
                color.a = Scale(original, opacity);
                image.color = color;
            }
        }
    }
}
