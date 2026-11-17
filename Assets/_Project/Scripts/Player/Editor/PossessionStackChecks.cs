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
    /// 빙의 스택(#424, TC-50·TC-51) Editor 회귀 검사. Preview Scene에서 실제 PossessionStacks·PlayerStateController를 연결한다.
    /// 메뉴 Tools/Soul Shift/Check Possession Stacks 또는 batch -executeMethod SoulShift.Player.Editor.PossessionStackChecks.Run.
    /// </summary>
    public static class PossessionStackChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("Tools/Soul Shift/Check Possession Stacks")]
        public static void Run()
        {
            Debug.Log(Main());
        }

        public static string Main()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit mode에서 실행하세요.");
            CheckRules();

            var preview = EditorSceneManager.NewPreviewScene();
            var assets = new List<Object>();
            GameObject owner = null;
            try
            {
                owner = new GameObject("PossessionStackChecks");
                owner.SetActive(false);
                SceneManager.MoveGameObjectToScene(owner, preview);
                owner.AddComponent<Rigidbody2D>();
                owner.AddComponent<PlayerMovement>();
                var player = owner.AddComponent<PlayerStateController>();
                var stacks = owner.AddComponent<PossessionStacks>();
                Call(owner.GetComponent<PlayerMovement>(), "Awake");
                Call(player, "Awake");
                Call(stacks, "Awake");
                var fx = owner.AddComponent<PossessionStackFx>();
                Call(fx, "Awake");
                Call(fx, "OnEnable");

                var knight = MakeBody("knight", 100f, 10f, assets);
                var mage = MakeBody("mage", 80f, 8f, assets);

                // 종류별 집계와 50 상한
                for (var i = 0; i < 60; i++) stacks.RecordPossession(knight);
                stacks.RecordPossession(mage);
                Check(stacks.GetStacks(knight) == 50, "기사 50스택 상한: " + stacks.GetStacks(knight));
                Check(stacks.GetStacks(mage) == 1, "마법사는 따로 집계");
                Check(stacks.GetTier(knight) == 5, "50스택 단계 5");
                Check(Mathf.Approximately(stacks.GetAttackMultiplier(knight), 1.25f), "50스택 공격력 ×1.25");
                Check(Mathf.Approximately(stacks.GetAttackDamage(knight), 12.5f), "공격력 소수 유지 12.5");
                Check(stacks.GetMaxHp(knight) == 125f, "50스택 최대 HP 125");

                // 초기화
                stacks.ResetForNewRun();
                Check(stacks.GetStacks(knight) == 0 && stacks.GetStacks(mage) == 0, "새 런 초기화");

                // 임계 도달 빙의: 보너스 반영 최대 HP로 시작, TierReached 1회
                var tierEvents = 0;
                var stackEvents = 0;
                stacks.TierReached += (_, __) => tierEvents++;
                stacks.StackChanged += (_, __) => stackEvents++;
                PossessionStacks.Record record = default;
                for (var i = 0; i < 9; i++) stacks.Announce(stacks.RecordPossession(knight));
                Check(tierEvents == 0 && stackEvents == 9, "9스택까지 임계 이벤트 없음");
                record = stacks.RecordPossession(knight);
                Check(record.ReachedNewTier && record.Tier == 1, "10번째에서 단계 1 도달");
                Check(player.EnterBody(knight), "육체 진입");
                Check(player.MaxHp == 105f, "10스택 최대 HP 105: " + player.MaxHp);
                Check(player.CurrentHp == 105f, "영혼→육체는 보너스 반영 최대 HP로 시작: " + player.CurrentHp);
                var priorTimeScale = Time.timeScale;
                Time.timeScale = 0f; // 정지(능력 선택·메뉴 등) 중에는 표시를 미룬다.
                stacks.Announce(record);
                for (var frame = 0; frame < 6; frame++) Call(stacks, "Update");
                Check(!fx.IsPlaying, "정지 중에는 레벨업 이펙트를 미룸");
                Time.timeScale = priorTimeScale;
                Check(!fx.IsPlaying, "정지가 풀린 직후에는 몇 프레임 더 기다림");
                for (var frame = 0; frame < 4; frame++) Call(stacks, "Update");
                Check(tierEvents == 1, "TierReached 1회: " + tierEvents);
                Check(fx.IsPlaying, "임계 도달 시 레벨업 이펙트 재생");
                var levelUpFx = owner.transform.Find("StackLevelUpFx");
                Check(levelUpFx != null && levelUpFx.GetComponent<SpriteRenderer>().enabled && levelUpFx.GetComponent<SpriteRenderer>().sprite != null, "레벨업 이펙트 스프라이트 표시");
                Check(owner.transform.Find("StackUnlockFx") == null, "10스택(단계 1)에는 뾰로롱 없음");
                stacks.ResetForNewRun();
                Check(!fx.IsPlaying, "새 런 초기화 시 이펙트 정지");

                // 직접 전환은 이전 HP 비율을 보너스 반영 최대 HP에 적용한다.
                Check(player.TakeDamage(52.5f), "피해 적용");
                var mageRecord = stacks.RecordPossession(mage);
                Check(player.EnterBody(mage), "직접 전환");
                Check(player.MaxHp == 80f && player.CurrentHp == 40f, $"이전 HP 비율 50% → 40/80: {player.CurrentHp}/{player.MaxHp}");
                stacks.Announce(mageRecord);

                // 전환 실패 시 기록 되돌리기
                var before = stacks.GetStacks(mage);
                var undo = stacks.RecordPossession(mage);
                stacks.Undo(undo);
                Check(stacks.GetStacks(mage) == before, "Undo가 스택을 되돌림");

                // ID가 없는 육체(P1, PR #435 리뷰): 예외 없이 빙의가 되고 스택 집계만 건너뛴다.
                var noId = MakeBody(null, 90f, 9f, assets);
                var noIdRecord = stacks.RecordPossession(noId);
                Check(!noIdRecord.Changed && noIdRecord.Body == null, "ID 없는 육체는 기록하지 않음");
                stacks.Undo(noIdRecord);
                stacks.Announce(noIdRecord);
                Check(stacks.GetStacks(noId) == 0 && stacks.GetTier(noId) == 0, "ID 없는 육체 스택 0");
                Check(stacks.GetMaxHp(noId) == 90f, "ID 없는 육체 최대 HP는 기본값");
                Check(Mathf.Approximately(stacks.GetAttackMultiplier(noId), 1f), "ID 없는 육체 배율 1");
                Check(player.EnterBody(noId), "ID 없는 육체로도 EnterBody 성공");
                Check(stacks.GetStacks("") == 0 && stacks.GetStacks((string)null) == 0, "빈 ID 조회는 0");
                Check(stacks.GetStacks("mage") == stacks.GetStacks(mage), "ID로 읽어도 같은 값");

                // 50스택 스킨 공개(#478 리뷰): 도달 직후가 아니라 그 육체를 입은 채 연출이 끝난 뒤 1회만 발행하고, 새 판 초기화 후 다시 발행한다.
                stacks.ResetForNewRun();
                var revealEvents = 0;
                stacks.SkinRevealed += _ => revealEvents++;
                for (var i = 0; i < 50; i++) stacks.Announce(stacks.RecordPossession(knight));
                Check(!stacks.IsSkinRevealed(knight.Id), "50스택 도달 직후에는 스킨이 아직 공개되지 않음");
                Check(player.EnterBody(knight), "기사로 전환");
                for (var frame = 0; frame < 12; frame++) Call(stacks, "Update");
                Check(revealEvents == 1 && stacks.IsSkinRevealed(knight.Id), "연출이 끝나면 SkinRevealed 1회: " + revealEvents);
                for (var frame = 0; frame < 12; frame++) Call(stacks, "Update");
                Check(revealEvents == 1, "공개 뒤에는 다시 발행하지 않음: " + revealEvents);
                stacks.ResetForNewRun();
                Check(!stacks.IsSkinRevealed(knight.Id), "새 판 초기화로 스킨 공개 상태 해제");
                for (var i = 0; i < 50; i++) stacks.Announce(stacks.RecordPossession(knight));
                for (var frame = 0; frame < 12; frame++) Call(stacks, "Update");
                Check(revealEvents == 2 && stacks.IsSkinRevealed(knight.Id), "초기화 후 다시 50스택이면 재발행: " + revealEvents);

                return "PossessionStackChecks 통과";
            }
            finally
            {
                if (owner != null) Object.DestroyImmediate(owner);
                foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void CheckRules()
        {
            Check(PossessionStackRules.Tier(9, 10, 50) == 0, "9스택 단계 0");
            Check(PossessionStackRules.Tier(10, 10, 50) == 1 && PossessionStackRules.Tier(19, 10, 50) == 1, "10~19스택 단계 1");
            Check(PossessionStackRules.Tier(99, 10, 50) == 5, "상한 이후 단계 5");
            Check(Mathf.Approximately(PossessionStackRules.Multiplier(50, 10, 50, 0.05f), 1.25f), "50스택 ×1.25");
            Check(PossessionStackRules.ScaledMaxHp(150f, 10, 10, 50, 0.05f) == 158f, "157.5 → 158 반올림");
            Check(Mathf.Approximately(PossessionStackRules.ScaledAttack(10f, 10, 10, 50, 0.05f), 10.5f), "공격력 10.5");

            // 임계 도달 소리(#427): 단계 1~4는 레벨업음, 최대 단계는 레벨업음 + 뾰로롱. 클립은 Resources/SoulSfx에 있어야 한다.
            Check(!PossessionStackFx.EffectsForTier(0, 5).levelUp && PossessionStackFx.EffectsForTier(1, 5) == (true, false) && PossessionStackFx.EffectsForTier(5, 5) == (true, true), "단계별 이펙트 규칙");
            Check(SoulSfxBindings.StackTierSoundIds(0, 5).Length == 0, "단계 0은 소리 없음");
            CheckSequence(SoulSfxBindings.StackTierSoundIds(1, 5), "player.stack_levelup");
            CheckSequence(SoulSfxBindings.StackTierSoundIds(4, 5), "player.stack_levelup");
            CheckSequence(SoulSfxBindings.StackTierSoundIds(5, 5), "player.stack_unlock", "player.stack_levelup");
            Check(SoulSfxBindings.StackSoundGain("player.stack_unlock") > SoulSfxBindings.StackSoundGain("player.stack_levelup"), "뾰로롱 음량이 레벨업음보다 큼");
            Check(SoulSfxBindings.StackSoundPitch("player.stack_unlock") > 1f && SoulSfxBindings.StackSoundPitch("player.stack_levelup") == 1f, "뾰로롱만 피치를 올림");
            Check(Resources.Load<AudioClip>("SoulSfx/player.stack_levelup") != null, "레벨업 클립이 Resources/SoulSfx에 있어야 함");
            Check(Resources.Load<AudioClip>("SoulSfx/player.stack_unlock") != null, "뾰로롱 클립이 Resources/SoulSfx에 있어야 함");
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

        private static void CheckSequence(string[] actual, params string[] expected)
        {
            Check(string.Join(",", actual) == string.Join(",", expected), "소리 ID " + string.Join(",", actual) + " != " + string.Join(",", expected));
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("빙의 스택 점검 실패: " + message);
        }
    }
}
