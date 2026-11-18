using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Editor
{
    /// <summary>
    /// 상점 최대 체력 증가(#419)·체력 포션(#415)의 플레이어 쪽 Editor 점검. Preview Scene에서 실제 PlayerStateController를 쓴다.
    /// 메뉴 Tools/Soul Shift/Check Shop Player Link 또는 batch -executeMethod SoulShift.Player.Editor.ShopPlayerLinkChecks.Run.
    /// </summary>
    public static class ShopPlayerLinkChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Soul Shift/Check Shop Player Link")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode에서 실행하세요.");

            var preview = EditorSceneManager.NewPreviewScene();
            var assets = new List<Object>();
            GameObject owner = null;
            try
            {
                owner = new GameObject("ShopPlayerLinkChecks");
                owner.SetActive(false);
                SceneManager.MoveGameObjectToScene(owner, preview);
                owner.AddComponent<Rigidbody2D>();
                owner.AddComponent<PlayerMovement>();
                var player = owner.AddComponent<PlayerStateController>();
                Call(owner.GetComponent<PlayerMovement>(), "Awake");
                Call(player, "Awake");

                Check(owner.GetComponent<PlayerShopLink>() != null, "PlayerStateController가 PlayerShopLink를 붙인다");

                var knight = MakeBody("knight", 100f, 10f, assets);
                var mage = MakeBody("mage", 80f, 8f, assets);

                // 영혼 상태에서 구매: 값만 저장되고 다음 빙의에 반영된다.
                player.SetShopMaxHpBonus(10f);
                Check(player.MaxHp == 0f, "영혼 상태 최대 HP는 0");
                Check(player.EnterBody(knight), "기사 빙의");
                Check(Mathf.Approximately(player.MaxHp, 110f) && Mathf.Approximately(player.CurrentHp, 110f), $"빙의 HP는 합산 최대치로 시작: {player.CurrentHp}/{player.MaxHp}");

                // 육체 상태에서 구매: 최대 HP만 늘고 현재 HP는 그대로.
                Check(player.TakeDamage(40f) && Mathf.Approximately(player.CurrentHp, 70f), "피해 40 → HP 70");
                var notified = 0;
                player.HpChanged += (_, __) => notified++;
                player.SetShopMaxHpBonus(20f);
                Check(Mathf.Approximately(player.MaxHp, 120f), $"구매 후 최대 HP 120: {player.MaxHp}");
                Check(Mathf.Approximately(player.CurrentHp, 70f), $"구매 직후 현재 HP 불변: {player.CurrentHp}");
                Check(notified == 1, "HP 변경 알림 1회: " + notified);
                player.SetShopMaxHpBonus(20f);
                Check(notified == 1, "같은 값은 알리지 않는다");

                // 직접 빙의: 합산 최대 HP 기준 비율(70/120 → 80+20=100 기준).
                Check(player.EnterBody(mage), "마법사 직접 빙의");
                Check(Mathf.Approximately(player.MaxHp, 100f), $"마법사 최대 HP 80+20: {player.MaxHp}");
                Check(Mathf.Approximately(player.CurrentHp, Mathf.Floor(70f / 120f * 100f + 0.5f)), $"직접 빙의 HP 비율 유지: {player.CurrentHp}");

                // 체력 포션: 회복량 30, 최대 HP 초과 없음, 만피는 거부.
                var link = owner.GetComponent<PlayerShopLink>();
                var potion = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), link, typeof(PlayerShopLink).GetMethod("UseHealthPotion", Private));
                var before = player.CurrentHp;
                Check(potion() && Mathf.Approximately(player.CurrentHp, Mathf.Min(100f, before + 30f)), $"포션 +30(최대 초과 없음): {before}→{player.CurrentHp}");
                Check(potion() || Mathf.Approximately(player.CurrentHp, 100f), "포션을 더 쓰면 최대 HP에서 멈춘다");
                Check(!potion(), "만피에서는 사용을 막는다(수량 유지)");

                // 영혼 상태에서는 포션을 막는다.
                player.LeaveBody(BodyLeaveReason.Voluntary);
                Check(!potion(), "영혼 상태 포션 거부");

                // 순간이동(#415): 상점 효과가 이동 컴포넌트의 TryTeleport를 호출하고 Teleported를 한 번 알린다. 영혼 상태에서도 쓸 수 있다.
                var teleport = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), link, typeof(PlayerShopLink).GetMethod("UseTeleport", Private));
                var teleported = 0;
                owner.GetComponent<PlayerMovement>().Teleported += (_, __) => teleported++;
                // 점검용 오브젝트는 비활성이라 이동 컴포넌트가 꺼진 것으로 본다 → 사용을 거절해 수량이 유지된다(성공 경로는 PlayerTeleportPlayModeTests).
                Check(!teleport(), "이동 컴포넌트가 꺼져 있으면 순간이동을 거절한다(수량 유지)");
                Check(teleported == 0, "거절하면 순간이동 이벤트가 없다: " + teleported);

                // 새 판: 보너스 초기화.
                player.ResetForNewRun();
                Check(Mathf.Approximately(player.ShopMaxHpBonus, 0f), "새 판 상점 보너스 0");
                Check(player.EnterBody(knight) && Mathf.Approximately(player.MaxHp, 100f), "새 판 기사 최대 HP 100");

                return "ShopPlayerLinkChecks 통과";
            }
            finally
            {
                if (owner != null) Object.DestroyImmediate(owner);
                foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static BodyDefinition MakeBody(string id, float maxHp, float attack, List<Object> assets)
        {
            var body = ScriptableObject.CreateInstance<BodyDefinition>();
            assets.Add(body);
            typeof(BodyDefinition).GetField("id", Private).SetValue(body, id);
            typeof(BodyDefinition).GetField("maxHp", Private).SetValue(body, maxHp);
            typeof(BodyDefinition).GetField("attackDamage", Private).SetValue(body, attack);
            return body;
        }

        private static void Call(object target, string method)
        {
            target.GetType().GetMethod(method, Private).Invoke(target, null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("상점 플레이어 연결 점검 실패: " + message);
        }
    }
}
