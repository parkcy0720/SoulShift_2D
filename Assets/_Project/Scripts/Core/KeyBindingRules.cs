using System;
using System.Collections.Generic;

namespace SoulShift.Core
{
    /// <summary>
    /// 키 설정(#518) 정책. 바꿀 수 있는 키는 InputSystem_Actions의 이동 4방향(WASD 묶음), 빙의·상자 열기(Interact, 기본 Space), 상점 열기(Shop, 기본 P)뿐이다.
    /// 방향키(보조 이동)·아이템 1~6(C ShopSlotInput)·Esc(GameFlow)는 코드가 키를 직접 읽어 바꿀 수 없으므로 '고정'으로 보여 주고,
    /// 다른 키에 배정하지 못하게 막는다. 규칙(겹침 거절·고정 키 거절)은 임시로 정한 것이라 여기 한 곳에 둔다.
    /// </summary>
    public static class KeyBindingRules
    {
        /// <summary>바꿀 수 있는 키 한 줄. part가 null이면 묶음(composite)이 아닌 일반 바인딩이다.</summary>
        public readonly struct Entry
        {
            public Entry(string label, string action, string part, string defaultPath)
            {
                Label = label;
                Action = action;
                Part = part;
                DefaultPath = defaultPath;
            }

            public string Label { get; }
            public string Action { get; }
            public string Part { get; }
            public string DefaultPath { get; }
        }

        public enum Verdict
        {
            /// <summary>배정할 수 있다.</summary>
            Ok,

            /// <summary>키보드 키가 아니다.</summary>
            NotKeyboard,

            /// <summary>고정 키(Esc·1~6·방향키)라 쓸 수 없다.</summary>
            Reserved,

            /// <summary>바꿀 수 있는 다른 키와 겹친다.</summary>
            Duplicate,
        }

        public static readonly Entry[] Rebindable =
        {
            new Entry("위로 이동", "Move", "up", "<Keyboard>/w"),
            new Entry("아래로 이동", "Move", "down", "<Keyboard>/s"),
            new Entry("왼쪽 이동", "Move", "left", "<Keyboard>/a"),
            new Entry("오른쪽 이동", "Move", "right", "<Keyboard>/d"),
            new Entry("빙의·상자 열기", "Interact", null, "<Keyboard>/space"),
            new Entry("상점 열기", "Shop", null, "<Keyboard>/p"),
        };

        /// <summary>Rebindable에서 빙의·상자 열기(Interact) 줄의 번호.</summary>
        public const int InteractRow = 4;

        /// <summary>
        /// 키 배치 저장 형식 버전(#619). 1: 빙의 기본 키가 E → Space로 바뀐 뒤. 저장한 값이 이보다 낮으면 한 번 정책(ShouldResetSavedInteract)을 적용한다.
        /// </summary>
        public const int CurrentBindingVersion = 1;

        /// <summary>
        /// 옛 기본값 E를 저장해 둔 사용자 처리 정책(#619, 추천안·미확정 → 팀 확인 필요).
        /// true: 한 번만 E 저장을 지우고 새 기본 Space를 쓴다(이동 키 등 다른 저장은 유지). 옛 기본값 E는 '일부러 고른 E'와 구별되지 않고,
        /// 이동 중 실수로 누르지 않게 하려는 변경 취지가 사용자 전체에 적용되기 때문이다. 이후 사용자가 다시 E로 바꾸면 그대로 존중한다.
        /// false: 저장한 E를 그대로 둔다.
        /// </summary>
        public const bool ResetSavedOldDefaultInteract = true;

        /// <summary>저장 버전이 낮고, 빙의 줄에 저장된 키가 옛 기본값(E)이면 그 저장을 지워야 하는지.</summary>
        public static bool ShouldResetSavedInteract(int savedVersion, string savedInteractPath) =>
            ResetSavedOldDefaultInteract && savedVersion < 1 && Normalize(savedInteractPath) == "<keyboard>/e";

        /// <summary>바꿀 수 없는 키 안내(이름, 키).</summary>
        public static readonly (string label, string keys)[] Fixed =
        {
            ("보조 이동", "방향키"),
            ("아이템 사용", "1 ~ 6"),
            ("일시정지·뒤로", "Esc"),
        };

        private static readonly string[] ReservedPaths =
        {
            "<keyboard>/escape",
            "<keyboard>/1", "<keyboard>/2", "<keyboard>/3", "<keyboard>/4", "<keyboard>/5", "<keyboard>/6",
            "<keyboard>/uparrow", "<keyboard>/downarrow", "<keyboard>/leftarrow", "<keyboard>/rightarrow",
        };

        /// <summary>"/Keyboard/w"(컨트롤 경로)와 "&lt;Keyboard&gt;/w"(바인딩 경로)를 같은 꼴로 맞춘다. 대소문자 무시.</summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            var lower = path.Trim().ToLowerInvariant();
            if (lower.StartsWith("/keyboard/", StringComparison.Ordinal)) lower = "<keyboard>/" + lower.Substring("/keyboard/".Length);
            return lower;
        }

        public static bool IsReserved(string path) => Array.IndexOf(ReservedPaths, Normalize(path)) >= 0;

        /// <summary>
        /// entryIndex 줄에 newPath를 배정해도 되는지. currentPaths는 바꿀 수 있는 줄들의 지금 키(Rebindable 순서).
        /// 같은 줄에 같은 키를 다시 고르는 것은 괜찮다.
        /// </summary>
        public static Verdict Check(string newPath, int entryIndex, IReadOnlyList<string> currentPaths)
        {
            var normalized = Normalize(newPath);
            if (!normalized.StartsWith("<keyboard>/", StringComparison.Ordinal)) return Verdict.NotKeyboard;
            if (IsReserved(normalized)) return Verdict.Reserved;
            if (currentPaths != null)
            {
                for (var i = 0; i < currentPaths.Count; i++)
                {
                    if (i != entryIndex && Normalize(currentPaths[i]) == normalized) return Verdict.Duplicate;
                }
            }

            return Verdict.Ok;
        }

        /// <summary>거절 이유 안내 문구(시험 문구).</summary>
        public static string Message(Verdict verdict)
        {
            switch (verdict)
            {
                case Verdict.Ok: return string.Empty;
                case Verdict.NotKeyboard: return "키보드 키만 쓸 수 있습니다.";
                case Verdict.Reserved: return "고정된 키(Esc·1~6·방향키)는 쓸 수 없습니다.";
                default: return "이미 다른 동작에 쓰는 키입니다.";
            }
        }
    }
}
