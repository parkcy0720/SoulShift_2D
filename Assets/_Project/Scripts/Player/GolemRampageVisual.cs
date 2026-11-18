using System;
using System.Collections.Generic;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 거석 폭주(#299) 구르기 연출. 골렘뿐 아니라 구르는 모든 육체와 영혼이 돌이 된다. PlayerMovement.IsRolling을 읽어 Start(바위가 모임) → Roll(구르기 루프) → End(돌조각으로 흩어짐)를
    /// 몸 렌더러에 직접 그리고, 구르는 동안 뒤로 먼지·파편(Trail)을 남긴다. 구르기 시작·종료·지속시간은 스킬(C)이 정하고 이 컴포넌트는 표시만 한다.
    /// 상태 교체·직접 빙의·재시작으로 구르기가 끊기면 End(돌조각으로 흩어짐)를 재생한 뒤 원래 외형으로 돌아간다.
    /// 빙의 연출이 시작되면 그쪽에 외형을 양보하며 즉시 접고, 비활성화되면 End 없이 바로 돌아간다.
    /// 공격 포즈·붕괴 경고가 외형을 같이 쓰는 중에는 끝나도 외형 제어를 풀지 않는다(풀기는 마지막으로 쓰던 쪽이 한다).
    /// 피해가 적용된 접촉에는 스킬(GolemBoulderRampageSkill)의 ContactHit 신호를 받아 맞은 적 위치에서 Impact를 1회 재생한다(밀쳐내기 방향 8방향).
    /// 신호는 피해가 실제로 들어간 순간에만 오므로 거절된 접촉에서는 나오지 않는다.
    /// </summary>
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerStateController), typeof(PlayerSpriteAnimator))]
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class GolemRampageVisual : MonoBehaviour
    {
        private const int DirectionCount = 8;
        private const int DirectionalFrames = 5;

        [Header("스프라이트 (Tools/SoulShift/Art/Apply Golem Rampage Visual 이 채운다)")]
        [SerializeField, Tooltip("구르기 루프 6프레임(방향 공통).")] private Sprite[] rollFrames = Array.Empty<Sprite>();
        [SerializeField, Tooltip("방향 8 × 5프레임, 방향 순서 S,SW,W,NW,N,NE,E,SE.")] private Sprite[] startFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] endFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] trailFrames = Array.Empty<Sprite>();
        [SerializeField, Tooltip("접촉 Impact. 방향 8 × 5프레임, 방향 순서 S,SW,W,NW,N,NE,E,SE.")] private Sprite[] impactFrames = Array.Empty<Sprite>();

        [Header("재생 속도 (임시값, README_KO 기준)")]
        [SerializeField, Min(1f)] private float startFps = 20f;
        [SerializeField, Min(1f)] private float rollFps = 12f;
        [SerializeField, Min(1f)] private float endFps = 20f;
        [SerializeField, Min(1f)] private float trailFps = 16f;
        [SerializeField, Min(0.01f)] private float trailInterval = 0.09f;
        [SerializeField, Min(1f)] private float impactFps = 20f;

        private enum Phase { None, Start, Roll, End }

        private struct Puff
        {
            public GameObject Object;
            public SpriteRenderer Renderer;
            public float Age;
            public int Row;
            public bool Impact;
        }

        private const float SkillSearchInterval = 0.5f;
        private GolemBoulderRampageSkill skill;
        private float nextSkillSearch;

        private PlayerMovement movement;
        private PlayerStateController state;
        private PlayerSpriteAnimator spriteAnimator;
        private SpriteRenderer mainRenderer;
        private PossessionEffect possession;
        private BodyAttackEffect bodyAttack;
        private SoulAttackEffect soulAttack;
        private CollapseEffect collapseEffect;
        private Phase phase;
        private float phaseTime;
        private int row;
        private bool ownsOverride;
        private float nextTrail;
        private readonly List<Puff> puffs = new List<Puff>();

        public bool IsPlaying => phase != Phase.None;

        /// <summary>점검용. 월드에 남아 있는 먼지 오브젝트 수.</summary>
        public int PuffCount => puffs.Count;

        private bool HasSprites => rollFrames.Length > 0 && startFrames.Length >= DirectionCount * DirectionalFrames
                                   && endFrames.Length >= DirectionCount * DirectionalFrames;

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            state = GetComponent<PlayerStateController>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            mainRenderer = GetComponent<SpriteRenderer>();
            possession = GetComponent<PossessionEffect>();
            bodyAttack = GetComponent<BodyAttackEffect>();
            soulAttack = GetComponent<SoulAttackEffect>();
            collapseEffect = GetComponent<CollapseEffect>();
        }

        private bool IsPossessionPlaying() => possession != null && possession.IsPlaying;

        // 이 컴포넌트 말고 외형 제어(SetVisualOverride)를 쥐고 있는 연출이 있는지. 있으면 끝날 때 풀지 않는다.
        private bool IsOverrideHeldByOthers() =>
            IsPossessionPlaying()
            || (bodyAttack != null && bodyAttack.IsPosing)
            || (soulAttack != null && soulAttack.IsPosing)
            || (collapseEffect != null && collapseEffect.IsWarning);

        // 거석 폭주 스킬은 획득할 때 붙으므로 아직 없으면 가끔 다시 찾아 ContactHit을 듣는다. 스킬이 사라지면 다시 찾는다.
        private void TrySubscribeSkill()
        {
            if (skill != null || Time.unscaledTime < nextSkillSearch) return;

            nextSkillSearch = Time.unscaledTime + SkillSearchInterval;
            skill = GetComponentInChildren<GolemBoulderRampageSkill>(true);
            if (skill != null) skill.ContactHit += OnContactHit;
        }

        private void UnsubscribeSkill()
        {
            if (skill != null) skill.ContactHit -= OnContactHit;
            skill = null;
        }

        /// <summary>피해가 실제로 들어간 접촉 위치에서 Impact를 한 번 재생한다. 방향은 골렘에서 맞은 적으로 향하는 쪽(밀쳐내기 방향)이다.</summary>
        private void OnContactHit(Vector2 position)
        {
            if (impactFrames.Length < DirectionCount * DirectionalFrames) return;

            Vector2 offset = position - (Vector2)transform.position;
            int impactRow = PlayerSpriteAnimator.DirectionIndex(offset.sqrMagnitude > 0.0001f ? offset : movement.RollDirection);
            var go = new GameObject("GolemRampageImpact");
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = mainRenderer.sortingLayerID;
            renderer.sortingOrder = mainRenderer.sortingOrder + 1;
            renderer.sprite = impactFrames[impactRow * DirectionalFrames];
            puffs.Add(new Puff { Object = go, Renderer = renderer, Age = 0f, Row = impactRow, Impact = true });
        }

        private void LateUpdate()
        {
            TrySubscribeSkill();
            AdvancePuffs(Time.deltaTime);
            if (!HasSprites) return;

            // 구르는 도중 빙의 연출이 시작되면 그쪽이 외형을 쓰도록 즉시 접는다.
            if (phase != Phase.None && IsPossessionPlaying()) { Finish(); return; }

            // 공격 포즈 등이 먼저 외형 제어를 풀어도 구르는 동안은 Animator가 켜지지 않게 다시 잡는다(이미 잡혀 있으면 아무 일도 없다).
            if (phase != Phase.None) spriteAnimator.SetVisualOverride(true);

            // 육체든 영혼이든 구르는 동안은 돌이 된다. 형태가 바뀌어 구르기가 끊기면 End를 거쳐 돌아온다.
            bool rolling = movement.IsRolling;

            switch (phase)
            {
                case Phase.None:
                    // 공격 포즈 같은 다른 연출이 외형을 쥐고 있어도 구르기가 우선한다. 빙의 연출 중에만 양보한다.
                    if (rolling && !IsPossessionPlaying()) Begin();
                    break;
                case Phase.Start:
                    if (!rolling) { EnterEnd(); break; }
                    row = PlayerSpriteAnimator.DirectionIndex(movement.RollDirection);
                    if (Draw(startFrames, row * DirectionalFrames, DirectionalFrames, startFps)) EnterRoll();
                    SpawnTrail();
                    break;
                case Phase.Roll:
                    if (!rolling) { EnterEnd(); break; }
                    row = PlayerSpriteAnimator.DirectionIndex(movement.RollDirection);
                    DrawLoop(rollFrames, rollFps);
                    SpawnTrail();
                    break;
                case Phase.End:
                    if (rolling) { Begin(); break; }
                    if (Draw(endFrames, row * DirectionalFrames, DirectionalFrames, endFps)) Finish();
                    break;
            }
        }

        private void Begin()
        {
            if (!ownsOverride)
            {
                spriteAnimator.SetVisualOverride(true);
                ownsOverride = true;
            }

            row = PlayerSpriteAnimator.DirectionIndex(movement.RollDirection);
            phase = Phase.Start;
            phaseTime = 0f;
            nextTrail = 0f;
            Draw(startFrames, row * DirectionalFrames, DirectionalFrames, startFps);
        }

        private void EnterRoll() { phase = Phase.Roll; phaseTime = 0f; }

        private void EnterEnd() { phase = Phase.End; phaseTime = 0f; }

        /// <summary>한 번 재생. 마지막 프레임까지 보여 준 뒤 true.</summary>
        private bool Draw(Sprite[] frames, int start, int count, float fps)
        {
            phaseTime += Time.deltaTime;
            int index = Mathf.FloorToInt(phaseTime * fps);
            mainRenderer.sprite = frames[start + Mathf.Min(count - 1, index)];
            return index >= count;
        }

        private void DrawLoop(Sprite[] frames, float fps)
        {
            phaseTime += Time.deltaTime;
            mainRenderer.sprite = frames[Mathf.FloorToInt(phaseTime * fps) % frames.Length];
        }

        private void SpawnTrail()
        {
            if (trailFrames.Length < DirectionCount * DirectionalFrames) return;
            nextTrail -= Time.deltaTime;
            if (nextTrail > 0f) return;
            nextTrail = trailInterval;

            // 월드 공간에 남겨 몸을 따라오지 않게 한다. 몸 스프라이트 바로 뒤에 그린다.
            var go = new GameObject("GolemRampageTrail");
            go.transform.position = transform.position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = mainRenderer.sortingLayerID;
            renderer.sortingOrder = mainRenderer.sortingOrder - 1;
            renderer.sprite = trailFrames[row * DirectionalFrames];
            puffs.Add(new Puff { Object = go, Renderer = renderer, Age = 0f, Row = row });
        }

        private void AdvancePuffs(float deltaTime)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var puff = puffs[i];
                puff.Age += deltaTime;
                int index = Mathf.FloorToInt(puff.Age * (puff.Impact ? impactFps : trailFps));
                if (puff.Object == null || index >= DirectionalFrames)
                {
                    if (puff.Object != null) Destroy(puff.Object);
                    puffs.RemoveAt(i);
                    continue;
                }

                puff.Renderer.sprite = (puff.Impact ? impactFrames : trailFrames)[puff.Row * DirectionalFrames + index];
                puffs[i] = puff;
            }
        }

        private void Finish()
        {
            phase = Phase.None;
            if (!ownsOverride) return;
            ownsOverride = false;
            // 빙의 연출·공격 포즈·붕괴 경고가 외형을 쓰는 중이면 그쪽이 정리하도록 놓지 않는다.
            if (!IsOverrideHeldByOthers()) spriteAnimator.SetVisualOverride(false);
        }

        /// <summary>
        /// 새 런(재시작)에서 구르기 연출을 End 없이 즉시 지운다. 먼지·단계·시간을 비우고, 이 컴포넌트가 쥔 외형 제어를 놓는다
        /// (다른 연출이 쥐고 있으면 그쪽이 놓는다). 꺼진 상태에서도 호출할 수 있다.
        /// </summary>
        public void ResetForNewRun()
        {
            ClearPuffs();
            phase = Phase.None;
            phaseTime = 0f;
            nextTrail = 0f;
            row = 0;
            if (!ownsOverride) return;
            ownsOverride = false;
            if (spriteAnimator != null && !IsOverrideHeldByOthers()) spriteAnimator.SetVisualOverride(false);
        }

        private void ClearPuffs()
        {
            foreach (var puff in puffs)
            {
                if (puff.Object == null) continue;
                if (Application.isPlaying) Destroy(puff.Object);
                else DestroyImmediate(puff.Object); // Editor 점검(Edit mode)에서는 Destroy를 쓸 수 없다.
            }
            puffs.Clear();
        }

        private void OnDisable()
        {
            UnsubscribeSkill();
            ClearPuffs();
            if (phase != Phase.None) Finish();
        }
    }
}
