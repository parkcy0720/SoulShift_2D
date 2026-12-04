using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 혼잣말 대사 on/off 저장 값(AD4-19·AD-Q61, #701). GameSettings와 같은 방식(PlayerPrefs 키 하나, 기본 ON)이다.
    /// D(#703)가 설정 화면 버튼에서 <see cref="Enabled"/>를 읽고 쓴다.
    /// </summary>
    public static class SoulMonologueSettings
    {
        public const string EnabledKey = "settings.monologueEnabled";

        private static bool loaded;
        private static bool enabled = true;

        /// <summary>값이 바뀌면 한 번 부른다(저장 뒤).</summary>
        public static event Action Changed;

        public static bool Enabled
        {
            get { EnsureLoaded(); return enabled; }
            set
            {
                EnsureLoaded();
                if (enabled == value) return;
                enabled = value;
                PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>저장된 값을 다시 읽는다(시험에서 PlayerPrefs를 바꾼 뒤 쓴다).</summary>
        public static void Reload()
        {
            loaded = false;
            EnsureLoaded();
            Changed?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            enabled = PlayerPrefs.GetInt(EnabledKey, 1) != 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { loaded = false; Changed = null; }
    }
}
