using System;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 사용자 설정(#518): 배경음·효과음 크기, 스토리 켜기/끄기, 혼잣말 켜기/끄기(#703), 키 배치. PlayerPrefs에 저장해 다음 실행에도 유지한다.
    /// 소리는 믹서 없이 나눈다: BGM(BgmDirector)만 AudioSource.ignoreListenerVolume으로 전체 볼륨을 무시하고 배경음 크기를 곱하며,
    /// 나머지 소리(효과음·환경음·UI)는 AudioListener.volume = 효과음 크기를 따른다. 그래서 다른 담당의 소리 코드를 고치지 않는다.
    /// </summary>
    public static class GameSettings
    {
        public const string BgmVolumeKey = "settings.bgmVolume";
        public const string SfxVolumeKey = "settings.sfxVolume";
        public const string StoryEnabledKey = "settings.storyEnabled";
        public const string InputOverridesKey = "settings.inputOverrides";
        public const string InputBindingsVersionKey = "settings.inputBindingsVersion";
        public const string HudBackgroundTransparencyKey = "settings.hudBackgroundTransparency";
        public const string MonologueEnabledKey = "settings.monologueEnabled";

        /// <summary>처음 실행할 때의 크기(시험값). 0~1.</summary>
        public const float DefaultVolume = 1f;

        /// <summary>HUD 배경 투명도 기본값 70%(불투명도 30%). #633 결정(2026-11-28, 이전 30%). 글자·아이콘·게이지에는 적용하지 않는다.</summary>
        public const float DefaultHudBackgroundTransparency = 0.7f;

        private static bool loaded;
        private static float bgmVolume = DefaultVolume;
        private static float sfxVolume = DefaultVolume;
        private static bool storyEnabled = true;
        private static bool monologueEnabled = true;
        private static float hudBackgroundTransparency = DefaultHudBackgroundTransparency;

        /// <summary>값이 하나라도 바뀌면 한 번 부른다(저장·적용 뒤).</summary>
        public static event Action Changed;

        /// <summary>배경음 크기(0~1). BgmDirector가 곡 크기에 곱한다.</summary>
        public static float BgmVolume
        {
            get { EnsureLoaded(); return bgmVolume; }
            set
            {
                EnsureLoaded();
                var clamped = ClampVolume(value);
                if (Mathf.Approximately(clamped, bgmVolume)) return;
                bgmVolume = clamped;
                PlayerPrefs.SetFloat(BgmVolumeKey, bgmVolume);
                Save();
            }
        }

        /// <summary>효과음 크기(0~1). AudioListener.volume으로 BGM 외 모든 소리에 적용한다.</summary>
        public static float SfxVolume
        {
            get { EnsureLoaded(); return sfxVolume; }
            set
            {
                EnsureLoaded();
                var clamped = ClampVolume(value);
                if (Mathf.Approximately(clamped, sfxVolume)) return;
                sfxVolume = clamped;
                AudioListener.volume = sfxVolume;
                PlayerPrefs.SetFloat(SfxVolumeKey, sfxVolume);
                Save();
            }
        }

        /// <summary>HUD 배경 투명도(0~1, 기본 0.3). 0이면 원래 불투명도, 1이면 배경이 완전히 투명하다. 글자·아이콘·게이지에는 적용하지 않는다.</summary>
        public static float HudBackgroundTransparency
        {
            get { EnsureLoaded(); return hudBackgroundTransparency; }
            set
            {
                EnsureLoaded();
                var clamped = ClampTransparency(value);
                if (Mathf.Approximately(clamped, hudBackgroundTransparency)) return;
                hudBackgroundTransparency = clamped;
                PlayerPrefs.SetFloat(HudBackgroundTransparencyKey, hudBackgroundTransparency);
                Save();
            }
        }

        /// <summary>HUD 배경에 곱하는 불투명도 배율(1 - 투명도). 기본 0.7.</summary>
        public static float HudBackgroundOpacity => 1f - HudBackgroundTransparency;

        /// <summary>
        /// 도입·엔딩 스토리를 보여 줄지(기본 켜짐). 스토리 연출은 아직 없어(#334) 값만 저장한다. 연출이 생기면 이 값을 읽어 건너뛴다.
        /// </summary>
        public static bool StoryEnabled
        {
            get { EnsureLoaded(); return storyEnabled; }
            set
            {
                EnsureLoaded();
                if (storyEnabled == value) return;
                storyEnabled = value;
                PlayerPrefs.SetInt(StoryEnabledKey, value ? 1 : 0);
                Save();
            }
        }

        /// <summary>
        /// 영혼 혼잣말 말풍선을 보여 줄지(기본 켜짐, #703). 끄면 보스 등장 경고를 포함해 모든 혼잣말을 끄고 떠 있는 말풍선도 숨긴다(2026-12-03 결정).
        /// 이 값을 읽어 실제로 말풍선을 끄는 연결은 혼잣말 담당(A, SoulMonologueController)이 한다. 바뀌면 <see cref="Changed"/>가 불린다.
        /// </summary>
        public static bool MonologueEnabled
        {
            get { EnsureLoaded(); return monologueEnabled; }
            set
            {
                EnsureLoaded();
                if (monologueEnabled == value) return;
                monologueEnabled = value;
                PlayerPrefs.SetInt(MonologueEnabledKey, value ? 1 : 0);
                Save();
            }
        }

        public const string SuppressStoryInTestsKey = "SoulShift.SuppressStoryInTests";

        /// <summary>
        /// 테스트 실행 중 스토리 자동 재생을 막는다(#519). 에디터 세션 값이라 저장되지 않고 에디터를 끄면 사라진다(빌드에서는 항상 false).
        /// 테스트 실행이 시작되면 켜지고 끝나면 꺼진다(Core/Editor/StoryTestRunGuard). 스토리를 확인하는 시험은 SetUp에서 이 값을 꺼서 스토리를 켠다.
        /// 게임 진행을 확인하는 Main 시험이 StartGame 직후 PLAY를 기대하므로, 도입 스토리가 그 시험들을 막지 않게 한다.
        /// </summary>
        public static bool SuppressStoryForTests
        {
#if UNITY_EDITOR
            get => UnityEditor.SessionState.GetBool(SuppressStoryInTestsKey, false);
            set => UnityEditor.SessionState.SetBool(SuppressStoryInTestsKey, value);
#else
            get => false;
            set { }
#endif
        }

        /// <summary>스토리를 실제로 재생할지: 사용자 설정(StoryEnabled)이 켜져 있고 테스트 중 막기가 아닐 때.</summary>
        public static bool StoryPlaybackAllowed => StoryEnabled && !SuppressStoryForTests;

        /// <summary>바꾼 키 배치(InputActionAsset.SaveBindingOverridesAsJson). 바꾼 것이 없으면 빈 문자열.</summary>
        public static string InputOverridesJson
        {
            get => PlayerPrefs.GetString(InputOverridesKey, string.Empty);
            set
            {
                PlayerPrefs.SetString(InputOverridesKey, value ?? string.Empty);
                Save();
            }
        }

        /// <summary>저장한 키 배치의 형식 버전(#619). 0이면 옛 형식(빙의 기본 키가 E이던 때). KeyBindingRules.CurrentBindingVersion까지 올린다.</summary>
        public static int InputBindingsVersion
        {
            get => PlayerPrefs.GetInt(InputBindingsVersionKey, 0);
            set
            {
                PlayerPrefs.SetInt(InputBindingsVersionKey, value);
                Save();
            }
        }

        /// <summary>0~1로 자른다. NaN이면 기본값.</summary>
        public static float ClampVolume(float value) => float.IsNaN(value) ? DefaultVolume : Mathf.Clamp01(value);

        /// <summary>0~1로 자른다. NaN이면 기본 투명도(30%).</summary>
        public static float ClampTransparency(float value) => float.IsNaN(value) ? DefaultHudBackgroundTransparency : Mathf.Clamp01(value);

        /// <summary>슬라이더 옆 숫자. 0~100%.</summary>
        public static string FormatPercent(float volume) => Mathf.RoundToInt(ClampVolume(volume) * 100f) + "%";

        /// <summary>저장된 값을 다시 읽는다(시험에서 PlayerPrefs를 바꾼 뒤 쓴다).</summary>
        public static void Reload()
        {
            loaded = false;
            EnsureLoaded();
            Changed?.Invoke();
        }

        // 첫 Scene이 뜨기 전에 효과음 크기를 적용해 타이틀 효과음부터 저장된 크기로 나게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnStartup()
        {
            loaded = false;
            EnsureLoaded();
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            bgmVolume = ClampVolume(PlayerPrefs.GetFloat(BgmVolumeKey, DefaultVolume));
            sfxVolume = ClampVolume(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultVolume));
            storyEnabled = PlayerPrefs.GetInt(StoryEnabledKey, 1) != 0;
            monologueEnabled = PlayerPrefs.GetInt(MonologueEnabledKey, 1) != 0;
            hudBackgroundTransparency = ClampTransparency(PlayerPrefs.GetFloat(HudBackgroundTransparencyKey, DefaultHudBackgroundTransparency));
            AudioListener.volume = sfxVolume;
        }

        private static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
