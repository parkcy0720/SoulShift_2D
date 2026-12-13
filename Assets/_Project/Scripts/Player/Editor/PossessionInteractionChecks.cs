using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Editor
{
    /// <summary>
    /// E 판정(#422, TC-49) Editor 회귀 검사. 순수 규칙과, 임시 Scene에 놓은 실제 시체·상자로 HandleInteract를 확인한다.
    /// 메뉴 Tools/Soul Shift/Check Possession Interaction 또는 batch -executeMethod SoulShift.Player.Editor.PossessionInteractionChecks.Run.
    /// </summary>
    public static class PossessionInteractionChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Soul Shift/Check Possession Interaction")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode에서 실행하세요.");
            CheckRules();
            CheckWithRealObjects();
            return "PossessionInteractionChecks 통과";
        }

        private static void CheckRules()
        {
            var choose = (Func<bool, float, bool, float, bool, PossessionInteraction>)PossessionInteractionRules.Choose;
            Check(choose(true, 1f, true, 4f, false) == PossessionInteraction.Possess, "시체가 더 가까우면 빙의");
            Check(choose(true, 4f, true, 1f, false) == PossessionInteraction.OpenChest, "상자가 더 가까우면 상자");
            Check(choose(true, 2f, true, 2f, true) == PossessionInteraction.Possess, "같은 거리면 빙의 우선");
            Check(choose(false, 0f, true, 1f, true) == PossessionInteraction.OpenChest, "상자만 있으면 육체여도 자발 이탈 대신 상자");
            Check(choose(false, 0f, true, 1f, false) == PossessionInteraction.OpenChest, "영혼 상태에서도 상자");
            Check(choose(true, 1f, false, 0f, true) == PossessionInteraction.Possess, "시체만 있으면 빙의");
            Check(choose(false, 0f, false, 0f, true) == PossessionInteraction.LeaveBody, "아무것도 없으면 육체는 자발 이탈");
            Check(choose(false, 0f, false, 0f, false) == PossessionInteraction.None, "아무것도 없으면 영혼은 무동작");
        }

        private static void CheckWithRealObjects()
        {
            // 활성 Scene에 임시 오브젝트를 만들었다가 모두 지운다. 끝나면 Scene이 수정됨으로 표시될 수 있으니 batch 실행을 권장한다.
            var scene = SceneManager.GetActiveScene();
            var created = new List<Object>();
            var assets = new List<Object>();
            try
            {
                var owner = new GameObject("PossessionInteractionChecks");
                owner.SetActive(false);
                SceneManager.MoveGameObjectToScene(owner, scene);
                created.Add(owner);
                owner.AddComponent<Rigidbody2D>();
                owner.AddComponent<PlayerMovement>();
                var player = owner.AddComponent<PlayerStateController>();
                var possession = owner.AddComponent<PossessionSystem>();
                Call(owner.GetComponent<PlayerMovement>(), "Awake");
                Call(player, "Awake");
                Call(possession, "Awake");
                owner.transform.position = Vector3.zero;

                var knight = MakeBody("knight", 100f, assets);
                var farCorpse = MakeCorpse(scene, created, new Vector2(1.5f, 0f), knight);
                var nearChest = MakeChest(scene, created, new Vector2(-0.5f, 0f), 1);
                Physics2D.SyncTransforms();

                // 상자가 더 가까움: 상자만 열리고 시체는 그대로, 육체 유지
                Check(player.EnterBody(knight), "육체 진입");
                Check(possession.HandleInteract(), "상자가 더 가까울 때 E 성공");
                Check(nearChest.OpenCount == 1, "상자 열림");
                Check(farCorpse.IsPossessable, "시체는 소비되지 않음");
                Check(player.Form == PlayerForm.Body, "빙의·이탈 동시 처리 없음");

                // 열린 상자(CanOpen false)는 무시: 이제 시체가 대상이다
                Check(possession.HandleInteract(), "닫힌 상자 무시 후 시체 빙의");
                Check(!farCorpse.IsPossessable, "시체 소비됨");
                Check(nearChest.OpenCount == 1, "상자는 다시 열리지 않음");

                // 시체가 더 가까움
                var nearCorpse = MakeCorpse(scene, created, new Vector2(0.5f, 0f), knight);
                var farChest = MakeChest(scene, created, new Vector2(-1.5f, 0f), 1);
                Physics2D.SyncTransforms();
                Check(possession.HandleInteract(), "시체가 더 가까울 때 E 성공");
                Check(!nearCorpse.IsPossessable && farChest.OpenCount == 0, "시체만 처리");

                // 같은 거리: 빙의 우선
                var tieCorpse = MakeCorpse(scene, created, new Vector2(1f, 0f), knight);
                var tieChest = MakeChest(scene, created, new Vector2(-1f, 0f), 1);
                Physics2D.SyncTransforms();
                Check(possession.HandleInteract(), "같은 거리 E 성공");
                Check(!tieCorpse.IsPossessable && tieChest.OpenCount == 0, "같은 거리는 빙의 우선");
                tieChest.TryOpen(); // 정리: 이후 검사에서 대상이 되지 않게 닫는다.
                farChest.TryOpen();

                // 상자만 있을 때: 육체는 자발 이탈하지 않고, 영혼도 연다
                var lone = MakeChest(scene, created, new Vector2(0.8f, 0f), 0);
                Physics2D.SyncTransforms();
                Check(possession.HandleInteract() && lone.OpenCount == 1, "상자만 있으면 열기");
                Check(player.Form == PlayerForm.Body, "상자만 있어도 자발 이탈하지 않음");
                Check(player.LeaveBody(BodyLeaveReason.Voluntary), "영혼으로 전환");
                Check(possession.HandleInteract() && lone.OpenCount == 2, "영혼 상태에서도 상자 열기");

                // 범위 밖 상자는 대상이 아님
                lone.transform.position = new Vector3(5f, 0f, 0f);
                Physics2D.SyncTransforms();
                Check(!possession.HandleInteract() && lone.OpenCount == 2, "범위 밖 상자는 열리지 않음");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) Object.DestroyImmediate(obj);
                foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
            }
        }

        private static PlayerTestCorpse MakeCorpse(Scene scene, List<Object> created, Vector2 position, BodyDefinition body)
        {
            var go = new GameObject("TestCorpse");
            go.SetActive(false);
            SceneManager.MoveGameObjectToScene(go, scene);
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().isTrigger = true;
            var corpse = go.AddComponent<PlayerTestCorpse>();
            corpse.SetBody(body);
            go.SetActive(true);
            Call(corpse, "Awake");
            return corpse;
        }

        private static PlayerTestChest MakeChest(Scene scene, List<Object> created, Vector2 position, int openLimit)
        {
            var go = new GameObject("TestChest");
            SceneManager.MoveGameObjectToScene(go, scene);
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().isTrigger = true;
            var chest = go.AddComponent<PlayerTestChest>();
            chest.SetOpenLimit(openLimit);
            return chest;
        }

        private static BodyDefinition MakeBody(string id, float maxHp, List<Object> assets)
        {
            var body = ScriptableObject.CreateInstance<BodyDefinition>();
            assets.Add(body);
            typeof(BodyDefinition).GetField("id", Private).SetValue(body, id);
            typeof(BodyDefinition).GetField("maxHp", Private).SetValue(body, maxHp);
            return body;
        }

        private static void Call(object target, string method)
        {
            target.GetType().GetMethod(method, Private)?.Invoke(target, null);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("E 판정 점검 실패: " + message);
        }
    }
}
