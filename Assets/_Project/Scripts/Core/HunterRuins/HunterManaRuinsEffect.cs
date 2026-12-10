using System;
using System.Collections.Generic;
using SoulShift.MapEffects;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.HunterRuins
{
    /// <summary>
    /// 마력 유적 맵 효과(#551): 전투 시간 3초마다 새 회차를 만든다. 회차마다 생성 순간의 카메라 화면 ∩ 전투 영역 안에서
    /// 무작위 위치 여러 곳(#792: 기본 12곳)에 문양을 동시에 만들고 월드 좌표로 고정한다. 1초 예고(telegraph 프레임) 뒤 반경 1.5유닛으로 폭발(burst 프레임)하며
    /// 고정 피해 20을 회차당 한 번만 준다(마법사·영혼 면역, 쉴드는 TakeDamage가 막는다).
    /// 시간은 관리자가 부르는 Tick(dt)으로만 흐르므로 일시정지·맵 전환 연출 중에는 주기·예고·폭발이 모두 멈춘다.
    /// Remove는 남은 예고·폭발·예약된 회차를 모두 지운다.
    /// </summary>
    public sealed class HunterManaRuinsEffect : IMapEffect
    {
        public const float BurstSeconds = .4f;
        /// <summary>#792: 회색 바닥과 구분되는 마력 보라.</summary>
        public static readonly Color DefaultGlyphColor = new Color(200f / 255f, 110f / 255f, 1f, 1f);

        private sealed class Round
        {
            public readonly List<Vector2> Centers = new List<Vector2>();
            public readonly List<SpriteRenderer> Views = new List<SpriteRenderer>();
            public float Age;
            public bool Detonated;
        }

        private readonly Transform owner;
        private readonly PlayerStateController player;
        private readonly HunterRuinsArt art;
        private readonly HunterRuinsSorting sorting;
        private readonly Func<Rect> cameraView;
        private readonly Func<Rect> playable;
        private readonly System.Random random;
        private readonly List<Round> rounds = new List<Round>();
        private readonly List<Vector2> lastRoundCenters = new List<Vector2>();
        private readonly int glyphsPerRound;
        private readonly Color glyphColor;
        private readonly float fillAlpha;
        private IMapEffectContext context;
        private GameObject root;
        private Texture2D fillTexture;
        private Sprite fillSprite;
        private float untilNextRound;

        public HunterManaRuinsEffect(Transform parent, PlayerStateController target, HunterRuinsArt sprites, HunterRuinsSorting order,
            Func<Rect> visibleCameraRect, Func<Rect> battleArea, System.Random rng,
            int count = HunterRuinsGlyphRules.GlyphsPerRound, Color? color = null, float fill = .32f)
        {
            glyphsPerRound = Mathf.Max(1, count); glyphColor = color ?? DefaultGlyphColor; fillAlpha = Mathf.Clamp01(fill);
            owner = parent; player = target; art = sprites; sorting = order;
            cameraView = visibleCameraRect; playable = battleArea; random = rng ?? new System.Random();
        }

        /// <summary>지금까지 만든 회차 수.</summary>
        public int RoundsSpawned { get; private set; }

        /// <summary>폭발까지 끝난 회차 수.</summary>
        public int RoundsDetonated { get; private set; }

        /// <summary>화면에 남아 있는 문양(예고 중 + 폭발 중) 수.</summary>
        public int ActiveGlyphCount
        {
            get
            {
                var count = 0;
                foreach (var round in rounds) count += round.Views.Count;
                return count;
            }
        }

        /// <summary>가장 최근 회차의 문양 중심(월드 좌표, 생성 후 변하지 않는다).</summary>
        public IReadOnlyList<Vector2> LastRoundCenters => lastRoundCenters;

        /// <summary>회차가 폭발했을 때 실제 플레이어 HP를 깎은 피해 합계(시험·확인용).</summary>
        public float DamageDealt { get; private set; }

        /// <summary>가장 최근에 폭발한 회차가 플레이어에게 준 피해(맞지 않았거나 면역·쉴드면 0).</summary>
        public float LastRoundDamage { get; private set; }

        /// <summary>다음 회차까지 남은 전투 시간(초).</summary>
        public float SecondsUntilNextRound => untilNextRound;

        public void Apply(IMapEffectContext value)
        {
            Remove();
            context = value;
            root = new GameObject("HunterManaGlyphs");
            root.transform.SetParent(owner, false);
            BuildFillSprite();
            untilNextRound = HunterRuinsGlyphRules.IntervalSeconds;
        }

        public void Tick(float deltaTime)
        {
            if (context == null || !(deltaTime > 0f) || float.IsInfinity(deltaTime)) return;
            AdvanceRounds(deltaTime);
            untilNextRound -= deltaTime;
            if (untilNextRound <= 0f)
            {
                SpawnRound();
                // 지연이 길어도 회차를 한꺼번에 몰아 만들지 않는다: 남은 시간을 한 주기 안으로 맞춘다.
                untilNextRound = untilNextRound % HunterRuinsGlyphRules.IntervalSeconds + HunterRuinsGlyphRules.IntervalSeconds;
            }
        }

        // 정지(일시정지·맵 전환 연출) 중에는 관리자가 Tick을 부르지 않으므로 별도 처리가 필요 없다.
        public void Pause() { }

        public void Resume() { }

        public void Remove()
        {
            context = null;
            foreach (var round in rounds) DestroyViews(round);
            rounds.Clear();
            lastRoundCenters.Clear();
            RoundsSpawned = RoundsDetonated = 0;
            DamageDealt = LastRoundDamage = 0f;
            untilNextRound = 0f;
            if (root != null)
            {
                root.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
                root = null;
            }

            Discard(fillSprite); Discard(fillTexture);
            fillSprite = null; fillTexture = null;
        }

        // 예고 원 밑에 까는 반투명 원판(테두리는 진하게). 보이는 원과 폭발 반경이 같아 위험 범위가 그대로 보인다.
        private void BuildFillSprite()
        {
            var radius = HunterRuinsGlyphRules.VisibleRingRadiusPixels;
            var size = Mathf.CeilToInt(radius * 2f) + 2;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var distance = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                    var alpha = distance > radius ? 0f : distance > radius - 2f ? .85f : fillAlpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }

            fillTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            fillTexture.SetPixels32(pixels);
            fillTexture.Apply();
            fillSprite = Sprite.Create(fillTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), HunterRuinsGlyphRules.PixelsPerUnit);
        }

        private static void Discard(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(target); else UnityEngine.Object.DestroyImmediate(target);
        }

        private void SpawnRound()
        {
            var battle = playable();
            var view = cameraView != null ? cameraView() : battle;
            var area = HunterRuinsGlyphRules.PlacementArea(view, battle);
            // 카메라 화면과 전투 영역이 겹치지 않으면(비정상) 전투 영역 안에서 뽑는다.
            if (area.width <= 0f && area.height <= 0f) area = HunterRuinsGlyphRules.PlacementArea(battle, battle);
            var round = new Round();
            round.Centers.AddRange(HunterRuinsGlyphRules.PickPositions(area, glyphsPerRound, random));
            foreach (var center in round.Centers)
            {
                var go = new GameObject("RuinsGlyph");
                go.transform.SetParent(root.transform, false);
                // 월드 좌표로 고정한다. 플레이어·카메라의 자식이 아니고 이후 위치를 바꾸지 않는다.
                go.transform.position = center - HunterRuinsGlyphRules.RingCenterOffset;
                go.transform.localScale = Vector3.one * HunterRuinsGlyphRules.SpriteScale;
                var sprite = go.AddComponent<SpriteRenderer>();
                sprite.sprite = art.telegraph[0]; sprite.sharedMaterial = sorting.Material;
                sprite.sortingLayerID = sorting.LayerId; sprite.sortingOrder = sorting.GlyphOrder;
                sprite.color = glyphColor;
                var disc = new GameObject("RuinsGlyphFill");
                disc.transform.SetParent(go.transform, false);
                disc.transform.localPosition = HunterRuinsGlyphRules.RingCenterOffset / HunterRuinsGlyphRules.SpriteScale;
                var fill = disc.AddComponent<SpriteRenderer>();
                fill.sprite = fillSprite; fill.color = glyphColor; fill.sharedMaterial = sorting.Material;
                fill.sortingLayerID = sorting.LayerId; fill.sortingOrder = sorting.GlyphOrder - 1;
                round.Views.Add(sprite);
            }

            rounds.Add(round);
            lastRoundCenters.Clear(); lastRoundCenters.AddRange(round.Centers);
            RoundsSpawned++;
        }

        private void AdvanceRounds(float deltaTime)
        {
            for (var i = rounds.Count - 1; i >= 0; i--)
            {
                var round = rounds[i];
                round.Age += deltaTime;
                if (!round.Detonated)
                {
                    if (round.Age >= HunterRuinsGlyphRules.TelegraphSeconds) Detonate(round);
                    else ShowFrame(round, art.telegraph, round.Age / HunterRuinsGlyphRules.TelegraphSeconds);
                }

                if (round.Detonated)
                {
                    var burstAge = round.Age - HunterRuinsGlyphRules.TelegraphSeconds;
                    if (burstAge >= BurstSeconds) { DestroyViews(round); rounds.RemoveAt(i); }
                    else ShowFrame(round, art.burst, burstAge / BurstSeconds);
                }
            }
        }

        private void Detonate(Round round)
        {
            round.Detonated = true;
            RoundsDetonated++;
            ShowBurstLayout(round);
            ShowFrame(round, art.burst, 0f);
            // 면역은 폭발 순간의 몸으로 판정한다. 회차당 피해는 한 번이라 겹쳐 맞아도 최대 20이다.
            var target = player != null ? (Vector2)player.transform.position : default;
            var amount = player != null ? HunterRuinsGlyphRules.RoundDamage(round.Centers, target, context != null && context.IsImmune) : 0f;
            LastRoundDamage = 0f;
            if (amount <= 0f) return;
            var before = player.CurrentHp;
            player.TakeDamage(amount, null);
            LastRoundDamage = Mathf.Max(0f, before - player.CurrentHp);
            DamageDealt += LastRoundDamage;
        }

        // 폭발 그림은 캔버스와 원 중심이 예고 그림과 달라 위치를 다시 맞추고, 예고 원판은 감춘다.
        private static void ShowBurstLayout(Round round)
        {
            for (var i = 0; i < round.Views.Count; i++)
            {
                var view = round.Views[i];
                if (view == null) continue;
                view.transform.position = round.Centers[i] - HunterRuinsGlyphRules.BurstRingCenterOffset;
                foreach (Transform child in view.transform) child.gameObject.SetActive(false);
            }
        }

        private static void ShowFrame(Round round, Sprite[] frames, float progress)
        {
            var index = Mathf.Clamp((int)(Mathf.Clamp01(progress) * frames.Length), 0, frames.Length - 1);
            foreach (var view in round.Views) if (view != null) view.sprite = frames[index];
        }

        private static void DestroyViews(Round round)
        {
            foreach (var view in round.Views)
            {
                if (view == null) continue;
                view.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(view.gameObject); else UnityEngine.Object.DestroyImmediate(view.gameObject);
            }

            round.Views.Clear();
        }
    }
}
