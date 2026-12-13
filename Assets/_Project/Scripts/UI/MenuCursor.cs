using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulShift.UI
{
    public enum MenuSound { Confirm, Cancel }

    [Serializable]
    public struct MenuButtonEntry
    {
        public Button button;

        [Tooltip("누를 때 소리. 시작·재시작은 확인, 타이틀·종료처럼 나가는 버튼은 취소.")]
        public MenuSound sound;
    }

    /// <summary>
    /// 메뉴 화면 공통: 선택된 버튼 왼쪽에 커서를 붙이고, 선택 이동·확인·취소 효과음을 낸다.
    /// 버튼 동작(화면 전환)은 GameScreenController가 맡고, 여기서는 보이는 것과 소리만 다룬다.
    /// 화면이 막 열리며 첫 버튼이 자동 선택될 때는 이동 소리를 내지 않는다.
    /// </summary>
    public class MenuCursor : MonoBehaviour
    {
        [SerializeField] private UIPanel panel;
        [SerializeField] private MenuButtonEntry[] buttons = Array.Empty<MenuButtonEntry>();

        [Tooltip("선택된 버튼 왼쪽에 붙는 커서(8x8). 비우면 커서 없이 소리만 낸다.")]
        [SerializeField] private RectTransform cursor;

        [Tooltip("버튼 왼쪽 끝과 커서 사이 간격(px).")]
        [SerializeField] private int cursorGap = 4;

        [Header("효과음 (믹서·볼륨은 사운드 연결 확정 전 임시값)")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip moveClip;
        [SerializeField] private AudioClip confirmClip;
        [SerializeField] private AudioClip cancelClip;
        [SerializeField, Range(0f, 1f)] private float volume = 0.18f;

        private GameObject lastSelected;
        private bool wasVisible;

        private void Start()
        {
            foreach (var entry in buttons)
            {
                if (entry.button == null) continue;
                var clip = entry.sound == MenuSound.Cancel ? cancelClip : confirmClip;
                entry.button.onClick.AddListener(() => Play(clip));
            }

            HideCursor();
        }

        private void Update()
        {
            var visible = panel != null && panel.IsVisible;
            if (!visible)
            {
                if (wasVisible) HideCursor();
                wasVisible = false;
                lastSelected = null;
                return;
            }

            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == lastSelected)
            {
                wasVisible = true;
                return;
            }

            var target = FindButton(selected);
            if (target != null)
            {
                AttachCursor(target);
                if (wasVisible) Play(moveClip);
            }
            else
            {
                HideCursor();
            }

            lastSelected = selected;
            wasVisible = true;
        }

        private Button FindButton(GameObject selected)
        {
            if (selected == null) return null;
            foreach (var entry in buttons)
            {
                if (entry.button != null && entry.button.gameObject == selected) return entry.button;
            }

            return null;
        }

        // 버튼 자식으로 옮겨 버튼 왼쪽 가운데에 붙인다. 버튼 높이가 짝수라 세로 위치도 정수로 맞는다.
        private void AttachCursor(Button target)
        {
            if (cursor == null) return;
            cursor.SetParent(target.transform, false);
            cursor.anchorMin = cursor.anchorMax = new Vector2(0f, 0.5f);
            cursor.pivot = new Vector2(1f, 0.5f);
            cursor.anchoredPosition = new Vector2(-cursorGap, 0f);
            cursor.gameObject.SetActive(true);
        }

        private void HideCursor()
        {
            if (cursor != null) cursor.gameObject.SetActive(false);
        }

        private void Play(AudioClip clip)
        {
            if (clip != null && SoulShift.Player.SoulSfx.IsAvailable)
            {
                var id = clip == moveClip ? "ui.move" : clip == cancelClip ? "ui.cancel" : "ui.confirm";
                SoulShift.Player.SoulSfx.Play(id, volume * SoulShift.Player.SoulSfx.LegacyVolumeToBankGain, true);
                return;
            }
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
        }
    }
}
