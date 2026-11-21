using System;
using System.Collections.Generic;
using System.Reflection;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Player.DeveloperMode;
using SoulShift.Player.EditorTools;
using SoulShift.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 개발자 창(#393) 점검. Edit mode에서 실행한다(Awake 등은 리플렉션으로 직접 부른다).
/// 실제 프리팹(Resources/DeveloperWindow)과 실제 스킬·육체 데이터를 쓴다.
/// 실행: 이 파일을 Editor 폴더에 두고 batch mode에서 -executeMethod DeveloperWindowChecks.Run
/// </summary>
public static class DeveloperWindowChecks
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string CatalogPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/BodySkillCandidates_All.asset";
    private static readonly Vector2 Origin = new Vector2(20000f, 20000f);
    private static int passed;

    public static void Run()
    {
        try
        {
            Debug.Log("[DeveloperWindowChecks] " + Main());
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("[DeveloperWindowChecks] FAIL: " + exception);
            EditorApplication.Exit(1);
        }
    }

    public static string Main()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode required.");
        passed = 0;
        DeveloperWindowPrefabBuilder.Build();

        CheckRules();

        // batch mode의 저장되지 않은 기본 Scene에는 추가로 열 수 없으므로 그때는 빈 Scene 하나로 바꾼다.
        var original = SceneManager.GetActiveScene();
        var additive = !string.IsNullOrEmpty(original.path);
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(temporary);
        try
        {
            CheckPrefab();
            CheckToggleAndPauseReasons();
            CheckBossJump();
            CheckFinalBossJump();
            CheckSkills();
            CheckPlayerTools();
            return $"Developer window: {passed} checks PASS";
        }
        finally
        {
            Time.timeScale = 1f;
            if (additive)
            {
                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(temporary, true);
            }
        }
    }

    // ---------------------------------------------------------------- 규칙

    private static void CheckRules()
    {
        Check(DeveloperWindowRules.GetBossJumpBlockReason(true, false, false, false) == null, "보스 이동: 막을 이유가 없으면 허용");
        Check(DeveloperWindowRules.GetBossJumpBlockReason(false, false, false, false) == DeveloperWindowRules.MissingRunReason, "보스 이동: 런 시간 없음");
        Check(DeveloperWindowRules.GetBossJumpBlockReason(true, true, false, false) == DeveloperWindowRules.EncounterReason, "보스 이동: 연출·전투 중 차단");
        Check(DeveloperWindowRules.GetBossJumpBlockReason(true, false, true, false) == DeveloperWindowRules.EntranceReason, "보스 이동: 등장 연출 중 차단");
        Check(DeveloperWindowRules.GetBossJumpBlockReason(true, false, false, true) == DeveloperWindowRules.AlreadySpawnedReason, "보스 이동: 이미 등장한 보스 차단");
        Check(DeveloperWindowRules.ClampSkillLevel(0) == 1 && DeveloperWindowRules.ClampSkillLevel(11) == SkillDefinition.MaxLevel
              && DeveloperWindowRules.ClampSkillLevel(4) == 4, "스킬 레벨은 1~MaxLevel");

        var skills = LoadSkills();
        var all = DeveloperWindowRules.FilterSkills(skills, "  ");
        Check(all.Count == skills.Count, "빈 검색어는 전체 목록");
        var target = skills[0];
        var part = target.DisplayName.Substring(0, Math.Min(2, target.DisplayName.Length));
        var found = DeveloperWindowRules.FilterSkills(skills, part);
        Check(found.Contains(target) && found.TrueForAll(s => s.DisplayName.Contains(part) || s.Id.Contains(part)),
            "이름 일부로 검색");
        Check(DeveloperWindowRules.FilterSkills(skills, target.Id.ToUpperInvariant()).Contains(target), "ID는 대소문자 무시");
        Check(DeveloperWindowRules.FilterSkills(skills, "기사", s => s == target ? "기사" : null).Contains(target), "육체 이름으로 검색");
    }

    // ---------------------------------------------------------------- 프리팹

    private static void CheckPrefab()
    {
        var prefab = Resources.Load<DeveloperWindow>(DeveloperWindowBootstrap.ResourcePath);
        Check(prefab != null, "Resources/DeveloperWindow 프리팹이 있다");
        var view = (DeveloperWindowView)Field(prefab, "view");
        Check(view.window != null && !view.window.activeSelf, "창은 숨긴 상태로 저장");
        Check(view.tabButtons.Length == 3 && view.pages.Length == 3, "세 영역(탭) 구성");
        Check(view.bossButtons.Length == 3 && view.corpseButtons.Length == 4 && view.collapseButtons.Length == 4, "버튼 수(보스 3·시체 4·붕괴 4)");
        Check(view.ownedRows.Length == SkillInventory.Capacity, "보유 슬롯 10줄");
        var bodies = (BodyDefinition[])Field(prefab, "corpseBodies");
        Check(bodies.Length == 4 && bodies[0].Id == "knight" && bodies[1].Id == "mage" && bodies[2].Id == "assassin" && bodies[3].Id == "golem",
            "시체 육체 순서: 기사·마법사·암살자·골렘");
        Check(Field(prefab, "corpsePrefab") != null && Field(prefab, "skillCatalog") != null, "시체 프리팹·스킬 카탈로그 연결");
        var canvas = prefab.GetComponent<Canvas>();
        var scaler = prefab.GetComponent<CanvasScaler>();
        Check(canvas.renderMode == RenderMode.ScreenSpaceOverlay && scaler.referenceResolution == new Vector2(640f, 360f),
            "640x360 기준 Overlay Canvas");
    }

    // ---------------------------------------------------------------- 창 토글·정지

    private static void CheckToggleAndPauseReasons()
    {
        var objects = new List<Object>();
        try
        {
            var flow = CreateFlow(objects, GameState.Play);
            CreatePlayer(objects);
            var window = CreateWindow(objects);

            Check(window.Open() && window.IsOpen && flow.IsPausedFor(PauseReason.DeveloperTool) && flow.State == GameState.Pause,
                "열면 DeveloperTool 사유로 정지");
            window.Close();
            Check(!window.IsOpen && flow.State == GameState.Play, "닫으면 PLAY로 복귀");

            flow.Pause(PauseReason.Menu);
            window.Open();
            window.Close();
            Check(flow.State == GameState.Pause && flow.IsPausedFor(PauseReason.Menu) && !flow.IsPausedFor(PauseReason.DeveloperTool),
                "ESC 정지 중 창을 닫아도 메뉴 정지 유지");
            flow.Resume(PauseReason.Menu);

            flow.Pause(PauseReason.Selection);
            window.Open();
            window.Close();
            Check(flow.IsPausedFor(PauseReason.Selection) && flow.State == GameState.Pause, "스킬 선택 정지 유지");
            flow.Resume(PauseReason.Selection);

            window.Open();
            flow.TryChangeState(GameState.Start);
            Invoke(window, "Update");
            Check(!window.IsOpen && flow.State == GameState.Start, "타이틀로 나가면 창만 닫힘");
            Check(!window.Open() && !window.IsOpen, "PLAY·PAUSE가 아니면 열리지 않음");
        }
        finally { Cleanup(objects); }
    }

    // ---------------------------------------------------------------- 보스 시점 이동

    private static void CheckBossJump()
    {
        var objects = new List<Object>();
        try
        {
            var flow = CreateFlow(objects, GameState.Play);
            var host = Track(objects, new GameObject("Run"));
            var clock = host.AddComponent<RunClock>();
            SetField(clock, "gameFlow", flow);
            Invoke(clock, "Awake");
            var director = host.AddComponent<BossDirector>();
            SetField(director, "gameFlow", flow);
            SetField(director, "runClock", clock);
            Invoke(director, "Awake");
            var reached = new List<int>();
            clock.BossTimeReached += reached.Add;

            var player = CreatePlayer(objects);
            var body = AssetDatabase.LoadAssetAtPath<BodyDefinition>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            player.EnterBody(body);
            player.TakeDamage(10f);
            var hp = player.CurrentHp;

            var window = CreateWindow(objects);
            window.Open();
            var view = (DeveloperWindowView)Field(window, "view");
            Check(view.bossButtons[1].interactable && view.bossTimeTexts[1].text == RunClock.FormatTime(clock.GetBossTime(1)),
                "보스 시각은 RunClock 값을 표시");

            Check(window.JumpToBoss(1), "중간 보스 2 이동 성공");
            Check(!window.IsOpen && flow.State == GameState.Play, "이동하면 창이 닫히고 PLAY");
            Check(Mathf.Approximately(clock.Elapsed, clock.GetBossTime(1)) && clock.NextBossIndex == 1, "런 시간 10:00, 앞선 보스 건너뜀");

            LogAssertIgnore(() => Invoke(clock, "Update"));
            Check(reached.Count == 1 && reached[0] == 1, "선택한 보스(1)만 한 번 알림");
            Check(player.Form == PlayerForm.Body && player.CurrentBody == body && Mathf.Approximately(player.CurrentHp, hp),
                "육체·HP 유지");

            ((HashSet<int>)Field(director, "spawnedIndices")).Add(2);
            window.Open();
            Check(!view.bossButtons[2].interactable && !string.IsNullOrEmpty(view.bossReasonText.text), "이미 등장한 보스는 버튼 비활성·이유 표시");
            Check(!window.JumpToBoss(2) && window.IsOpen, "막힌 보스는 이동하지 않음");
            window.Close();
        }
        finally { Cleanup(objects); }
    }

    // 최종 보스로 바로 이동(리뷰 P3): 앞선 중간 보스 두 개를 건너뛰고 최종 보스만 알린다.
    // 이동 자체로는 클리어되지 않는다. 클리어는 BossDirector가 최종 보스 사망 때(IsFinal) 중간 보스 처치 여부와 무관하게 요청한다.
    private static void CheckFinalBossJump()
    {
        var objects = new List<Object>();
        try
        {
            var flow = CreateFlow(objects, GameState.Play);
            var host = Track(objects, new GameObject("Run"));
            var clock = host.AddComponent<RunClock>();
            SetField(clock, "gameFlow", flow);
            Invoke(clock, "Awake");
            var director = host.AddComponent<BossDirector>();
            SetField(director, "gameFlow", flow);
            SetField(director, "runClock", clock);
            Invoke(director, "Awake");
            var reached = new List<int>();
            clock.BossTimeReached += reached.Add;
            CreatePlayer(objects);

            var window = CreateWindow(objects);
            window.Open();
            Check(window.JumpToBoss(2), "최종 보스 이동 성공");
            Check(Mathf.Approximately(clock.Elapsed, clock.GetBossTime(2)) && clock.NextBossIndex == 2, "런 시간 15:00, 중간 보스 1·2 건너뜀");
            LogAssertIgnore(() => Invoke(clock, "Update"));
            Check(reached.Count == 1 && reached[0] == 2, "최종 보스(2)만 한 번 알림");
            Check(flow.State == GameState.Play, "이동만으로는 클리어되지 않음");
        }
        finally { Cleanup(objects); }
    }

    // ---------------------------------------------------------------- 스킬 관리

    private static void CheckSkills()
    {
        var objects = new List<Object>();
        try
        {
            var flow = CreateFlow(objects, GameState.Play);
            var player = CreatePlayer(objects);
            var inventory = player.GetComponent<SkillInventory>();
            var window = CreateWindow(objects);
            var skills = LoadSkills();
            window.Open();
            var view = (DeveloperWindowView)Field(window, "view");

            var collected = (List<SkillDefinition>)Field(window, "allSkills");
            Check(collected.Count == skills.Count, "스킬 목록을 카탈로그에서 수집(자동 스킬 세트가 없을 때)");

            SetField(window, "addLevel", 3);
            Invoke(window, "AddSkillFromSearch", skills[0]);
            Check(inventory.Count == 1 && inventory.Slots[0].Definition == skills[0] && inventory.Slots[0].Level == 3, "시작 레벨 3으로 실제 인벤토리에 추가");
            Check(view.ownedRows[0].nameText.text == skills[0].DisplayName && view.ownedRows[0].levelText.text == "Lv3", "보유 목록 표시");

            Invoke(window, "ChangeOwnedLevel", 0, 1);
            Check(inventory.Slots[0].Level == 4, "+ 로 레벨 업");
            Invoke(window, "ChangeOwnedLevel", 0, -1);
            Invoke(window, "ChangeOwnedLevel", 0, -1);
            Invoke(window, "ChangeOwnedLevel", 0, -1);
            Invoke(window, "ChangeOwnedLevel", 0, -1);
            Check(inventory.Slots[0].Level == 1 && !view.ownedRows[0].levelDownButton.interactable, "- 는 Lv1에서 멈춤");
            inventory.TrySetLevel(0, SkillDefinition.MaxLevel);
            Invoke(window, "ChangeOwnedLevel", 0, 1);
            Check(inventory.Slots[0].Level == SkillDefinition.MaxLevel, "+ 는 최대 레벨에서 멈춤");

            Invoke(window, "SetOwnedLevel", 0, 1);
            Check(inventory.Slots[0].Level == 1 && !view.ownedRows[0].levelMinButton.interactable
                && view.ownedRows[0].levelMaxButton.interactable, "Min 으로 Lv1");
            Invoke(window, "SetOwnedLevel", 0, SkillDefinition.MaxLevel);
            Check(inventory.Slots[0].Level == SkillDefinition.MaxLevel && !view.ownedRows[0].levelMaxButton.interactable
                && view.ownedRows[0].levelMinButton.interactable, "Max 로 최대 레벨");
            Invoke(window, "SetAddLevel", SkillDefinition.MaxLevel);
            Check((int)Field(window, "addLevel") == SkillDefinition.MaxLevel && !view.levelMaxButton.interactable, "시작 레벨 Max");
            Invoke(window, "SetAddLevel", 1);
            Check((int)Field(window, "addLevel") == 1 && !view.levelMinButton.interactable, "시작 레벨 Min");

            Invoke(window, "OnOwnedAction", 0);
            Check(inventory.Count == 0, "제거");

            SetField(window, "addLevel", 1);
            for (var i = 0; i < SkillInventory.Capacity; i++) Invoke(window, "AddSkillFromSearch", skills[i]);
            Check(inventory.IsFull, "10칸 채움");
            SetField(window, "addLevel", 5);
            var extra = skills[SkillInventory.Capacity];
            Invoke(window, "AddSkillFromSearch", extra);
            Check(inventory.FindSlotIndex(extra.Id) < 0 && Field(window, "pendingReplace") == (object)extra && view.replaceBar.activeSelf,
                "가득 차면 교체 대기(바로 넣지 않음)");
            Check(view.ownedRows[4].actionText.text == "교체", "보유 줄 버튼이 교체로 바뀜");
            var replaced = inventory.Slots[4].Definition;
            Invoke(window, "OnOwnedAction", 4);
            Check(inventory.Slots[4].Definition == extra && inventory.Slots[4].Level == 5 && inventory.FindSlotIndex(replaced.Id) < 0
                  && inventory.Count == SkillInventory.Capacity, "고른 슬롯을 Lv5 새 스킬로 교체");

            flow.Pause(PauseReason.Selection);
            Invoke(window, "OnOwnedAction", 0);
            Check(inventory.Count == SkillInventory.Capacity && view.skillMessageText.text == DeveloperWindowRules.SelectionOpenReason,
                "스킬 선택 화면 중에는 변경 차단");
            flow.Resume(PauseReason.Selection);

            window.Close();
            Check(inventory.Count == SkillInventory.Capacity, "창을 닫아도 스킬 유지");
        }
        finally { Cleanup(objects); }
    }

    // ---------------------------------------------------------------- 플레이어 테스트

    private static void CheckPlayerTools()
    {
        var objects = new List<Object>();
        try
        {
            var flow = CreateFlow(objects, GameState.Play);
            var player = CreatePlayer(objects);
            var collapse = player.GetComponent<CollapseSystem>();
            var possession = player.GetComponent<PossessionSystem>();
            var window = CreateWindow(objects);
            window.Open();
            var view = (DeveloperWindowView)Field(window, "view");

            Check(!view.collapseButtons[0].interactable && view.collapseStatusText.text == DeveloperWindowRules.SoulCollapseReason,
                "영혼 상태에서는 붕괴 버튼 비활성");
            Check(!window.SetCollapsePreset(2), "영혼 상태에서는 붕괴 설정 거부");

            var corpse = window.SpawnCorpse(2);
            Check(corpse != null && corpse.Body.Id == "assassin", "암살자 시체 생성");
            Invoke(corpse, "Awake"); // Edit mode에서는 Awake가 자동으로 불리지 않는다(실제 플레이에서는 생성 시 호출).
            corpse.SetBody(corpse.Body);
            var distance = Vector2.Distance(corpse.transform.position, player.transform.position);
            Check(distance > 0.5f && distance <= 1.7f, $"플레이어 근처에 생성 ({distance:0.00})");
            Physics2D.SyncTransforms();
            Check(possession.FindNearestCorpse() as PlayerTestCorpse == corpse, "PossessionSystem이 빙의 대상으로 찾음");

            window.Close();
            Check(possession.TryPossess() && player.Form == PlayerForm.Body && player.CurrentBody.Id == "assassin", "영혼 → 육체 빙의");

            var second = window.SpawnCorpse(3);
            Invoke(second, "Awake");
            second.SetBody(second.Body);
            Physics2D.SyncTransforms();
            Check(possession.TryPossess() && player.CurrentBody.Id == "golem", "육체 → 육체 직접 전환");

            window.Open();
            Check(view.collapseButtons[2].interactable, "육체 상태에서는 붕괴 버튼 활성");
            Check(window.SetCollapsePreset(2) && Mathf.Approximately(collapse.Value, 10f), "붕괴 10 설정");
            Check(view.collapseStatusText.text.Contains("10"), "붕괴 상태 표시");

            window.ToggleInvincible();
            Check(player.IsDamageBlockedForTesting && view.invincibleButtonText.text == "무적 ON", "무적 켜기");
            window.Close();
            Invoke(window, "LateUpdate");
            Check(view.invincibleBadge.activeSelf, "창을 닫아도 무적 표시");
            var hp = player.CurrentHp;
            Check(!player.TakeDamage(30f) && Mathf.Approximately(player.CurrentHp, hp), "무적 중 피해 차단");

            window.Open();
            window.ToggleInvincible();
            window.Close();
            Check(player.TakeDamage(30f) && player.CurrentHp < hp, "무적을 끄면 피해 적용");

            window.Open();
            window.ToggleInvincible();
            window.Close();
            player.ResetForNewRun();
            Invoke(window, "LateUpdate");
            Check(!player.IsDamageBlockedForTesting && !view.invincibleBadge.activeSelf, "새 런에서 무적 꺼짐");
        }
        finally { Cleanup(objects); }
    }

    // ---------------------------------------------------------------- 준비

    private static GameFlow CreateFlow(List<Object> objects, GameState state)
    {
        var flow = Track(objects, new GameObject("Flow")).AddComponent<GameFlow>();
        var so = new SerializedObject(flow);
        so.FindProperty("initialState").enumValueIndex = (int)state;
        so.FindProperty("logTransitions").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        Invoke(flow, "Awake");
        Check(GameFlow.Instance == flow, "GameFlow 준비");
        passed--; // 준비 단계는 점검 수에 넣지 않는다.
        return flow;
    }

    private static PlayerStateController CreatePlayer(List<Object> objects)
    {
        var go = Track(objects, new GameObject("Player"));
        go.transform.position = Origin;
        var body = go.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        go.AddComponent<CircleCollider2D>().radius = 0.3f;
        var movement = go.AddComponent<PlayerMovement>();
        Invoke(movement, "Awake");
        var player = go.AddComponent<PlayerStateController>();
        Invoke(player, "Awake");
        var collapse = go.AddComponent<CollapseSystem>();
        Invoke(collapse, "Awake");
        go.AddComponent<SkillInventory>();
        var possession = go.AddComponent<PossessionSystem>();
        Invoke(possession, "Awake");
        return player;
    }

    private static DeveloperWindow CreateWindow(List<Object> objects)
    {
        var prefab = Resources.Load<DeveloperWindow>(DeveloperWindowBootstrap.ResourcePath);
        var window = Object.Instantiate(prefab);
        Track(objects, window.gameObject);
        Invoke(window, "Awake");
        Invoke(window, "Start");
        return window;
    }

    private static List<SkillDefinition> LoadSkills()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(CatalogPath);
        var result = new List<SkillDefinition>();
        foreach (var bodyId in new[] { "knight", "mage", "assassin", "golem" })
            if (catalog.GetCandidates(bodyId, out var candidates) == SkillCandidateLookupResult.Success)
                foreach (var skill in candidates)
                    if (skill != null && skill.IsValid && !result.Contains(skill)) result.Add(skill);
        Check(result.Count > SkillInventory.Capacity, "실제 스킬이 11개 이상");
        passed--;
        return result;
    }

    private static T Track<T>(List<Object> objects, T item) where T : Object
    {
        objects.Add(item);
        return item;
    }

    private static void Cleanup(List<Object> objects)
    {
        for (var i = objects.Count - 1; i >= 0; i--)
            if (objects[i] != null) Object.DestroyImmediate(objects[i]);
        foreach (var corpse in Object.FindObjectsByType<PlayerTestCorpse>(FindObjectsSortMode.None))
            Object.DestroyImmediate(corpse.gameObject);
        Time.timeScale = 1f;
    }

    private static void LogAssertIgnore(Action action) => action();

    private static object Field(object target, string field)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            var info = type.GetField(field, Any);
            if (info != null) return info.GetValue(target);
        }
        throw new MissingFieldException(target.GetType().Name, field);
    }

    private static void SetField(object target, string field, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            var info = type.GetField(field, Any);
            if (info == null) continue;
            info.SetValue(target, value);
            return;
        }
        throw new MissingFieldException(target.GetType().Name, field);
    }

    private static object Invoke(object target, string method, params object[] args)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            foreach (var info in type.GetMethods(Any | BindingFlags.DeclaredOnly))
            {
                if (info.Name != method || info.GetParameters().Length != args.Length) continue;
                return info.Invoke(target, args);
            }
        }
        throw new MissingMethodException(target.GetType().Name, method);
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception("FAIL: " + label);
        passed++;
    }
}
