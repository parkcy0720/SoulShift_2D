#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 중간 보스 2종(Boss_Mid1 집행관, Boss_Mid2 감찰관)의 기본 공격 연결(#222)을 실제 프리팹으로 확인한다.
    /// 방향별 Attack_ 클립 재생, 타격 프레임 시각에 피해 신호·실제 플레이어 피해가 한 번만 들어가는지,
    /// 사망·비활성·일시정지·파괴에서 피해 없이 정리되는지, 공격 중 이동이 멈추는지를 숫자로 본다.
    /// 측정값은 [BossAttack] 접두어로 Console에 남긴다. 플레이어 쪽(Assembly-CSharp)은 리플렉션으로 다룬다.
    /// </summary>
    public sealed class BossBasicAttackPlayModeTests
    {
        private const string Folder = "Assets/_Project/Prefabs/Bosses/";
        private static readonly string[] Names = { "Boss_Mid1", "Boss_Mid2" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        // 시트 규격(README): 8프레임, 타격 4번. 집행관 12FPS, 감찰관 16FPS.
        private static float FpsOf(string name) => name == "Boss_Mid1" ? 12f : 16f;
        private static string CharacterOf(string name) => name == "Boss_Mid1" ? "warden" : "inspector";

        private sealed class Attack
        {
            public float StartedAt;
            public float EndedAt = -1f;
            public readonly List<float> HitTimes = new List<float>();
            public string BodySpriteAtHit;
            public string FxSpriteAtHit;
            public bool EndedWithHit;
        }

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public EnemyBrain2D Brain;
            public BossAttackSequence Sequence;
            public Animator Animator;
            public SpriteRenderer Body;
            public SpriteRenderer Fx;
            public readonly List<Attack> Attacks = new List<Attack>();
            public Attack Current => Attacks.Count == 0 ? null : Attacks[Attacks.Count - 1];
        }

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
        }

        private Transform DummyTarget(Vector2 position)
        {
            var go = new GameObject("DummyTarget") { transform = { position = position } };
            spawned.Add(go);
            return go.transform;
        }

        private Boss SpawnBoss(string name, Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Brain = instance.GetComponent<EnemyBrain2D>(),
                Sequence = instance.GetComponent<BossAttackSequence>(),
                Animator = instance.GetComponentInChildren<Animator>(),
            };
            Assert.That(boss.Sequence, Is.Not.Null, name + "에 BossAttackSequence가 있어야 한다");
            boss.Brain.enabled = false; // Settle에서 켠다
            var visual = instance.transform.Find("Visual");
            boss.Body = visual.GetComponent<SpriteRenderer>();
            boss.Fx = visual.Find("AttackFx").GetComponent<SpriteRenderer>();

            boss.Sequence.AttackStarted += _ => boss.Attacks.Add(new Attack { StartedAt = Time.time });
            boss.Sequence.HitReached += _ =>
            {
                var attack = boss.Current;
                attack.HitTimes.Add(Time.time);
                attack.BodySpriteAtHit = boss.Body.sprite == null ? null : boss.Body.sprite.name;
                attack.FxSpriteAtHit = boss.Fx.sprite == null ? null : boss.Fx.sprite.name;
            };
            boss.Sequence.AttackEnded += hit =>
            {
                var attack = boss.Current;
                if (attack == null) return;
                attack.EndedAt = Time.time;
                attack.EndedWithHit = hit;
            };
            return boss;
        }

        /// <summary>프리팹·플레이어 생성 직후 첫 프레임들은 deltaTime이 크게 튀어 타이머가 한꺼번에 넘어갈 수 있어, 몇 프레임 안정시킨 뒤 공격을 시작시킨다.</summary>
        private static IEnumerator Settle(Boss boss)
        {
            for (var i = 0; i < 5; i++) yield return null;
            boss.Brain.enabled = true;
        }

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeout, string message)
        {
            var end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과: " + message);
                yield return null;
            }
        }

        private static IEnumerator WaitRealtime(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        private static Vector2 OffsetFor(int directionIndex, float distance)
        {
            // 행 순서 S, SW, W, NW, N, NE, E, SE에 맞는 단위 방향.
            var unit = new[]
            {
                new Vector2(0, -1), new Vector2(-1, -1), new Vector2(-1, 0), new Vector2(-1, 1),
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(1, -1),
            }[directionIndex].normalized;
            return unit * distance;
        }

        // ── 에셋·프리팹 구성 ─────────────────────────────────────────────

        [Test]
        public void Clips_AttackExistsForEightDirections_WithBodyFxCurvesAndContactTiming([ValueSource(nameof(Names))] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var controller = prefab.GetComponentInChildren<Animator>(true).runtimeAnimatorController;
            var clips = controller.animationClips.ToDictionary(c => c.name, c => c);
            var fps = FpsOf(name);
            foreach (var dir in Directions)
            {
                Assert.That(clips.ContainsKey("Attack_" + dir), Is.True, name + " Attack_" + dir);
                var clip = clips["Attack_" + dir];
                Assert.That(clip.frameRate, Is.EqualTo(fps), name + " fps");
                Assert.That(clip.isLooping, Is.False, "공격 클립은 반복하지 않는다");
                Assert.That(clip.length, Is.EqualTo(8f / fps).Within(0.001f), name + " 길이");

                var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                var body = bindings.Single(b => b.path == "");
                var fx = bindings.Single(b => b.path == "AttackFx");
                var bodyKeys = AnimationUtility.GetObjectReferenceCurve(clip, body);
                var fxKeys = AnimationUtility.GetObjectReferenceCurve(clip, fx);
                Assert.That(bodyKeys.Length, Is.EqualTo(8));
                Assert.That(fxKeys.Length, Is.EqualTo(8));
                Assert.That(bodyKeys[4].time, Is.EqualTo(4f / fps).Within(1e-4f), "4번 프레임이 타격 시각에 시작해야 한다");
                Assert.That(bodyKeys[0].value.name, Is.EqualTo($"{CharacterOf(name)}_attack_8dir_{dir}_0"));
                Assert.That(bodyKeys[4].value.name, Is.EqualTo($"{CharacterOf(name)}_attack_8dir_{dir}_4"));
                Assert.That(fxKeys[4].value.name, Is.EqualTo($"{CharacterOf(name)}_attack_fx_8dir_{dir}_4"), "FX도 같은 프레임");
            }
        }

        [Test]
        public void Prefab_HasOneDamagePath_AndFxChildAboveBody([ValueSource(nameof(Names))] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            var names = prefab.GetComponents<MonoBehaviour>().Select(b => b.GetType().Name).ToList();
            Assert.That(names, Does.Contain("BossAttackSequence"));
            Assert.That(names, Does.Contain("BossMeleeDamageAdapter"));
            Assert.That(names, Does.Not.Contain("EnemyMeleeDamageAdapter"), "요청 즉시 피해를 주는 어댑터가 남아 있으면 피해가 두 번 들어간다");

            var sequence = prefab.GetComponent<BossAttackSequence>();
            Assert.That(sequence.HitFrame, Is.EqualTo(4));
            Assert.That(sequence.FrameCount, Is.EqualTo(8));
            Assert.That(sequence.Fps, Is.EqualTo(FpsOf(name)));
            Assert.That(sequence.HitTime, Is.EqualTo(4f / FpsOf(name)).Within(1e-5f));

            var visual = prefab.transform.Find("Visual");
            var fx = visual.Find("AttackFx");
            Assert.That(fx, Is.Not.Null);
            Assert.That(fx.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(fx.localScale, Is.EqualTo(Vector3.one));
            var body = visual.GetComponent<SpriteRenderer>();
            var fxRenderer = fx.GetComponent<SpriteRenderer>();
            Assert.That(fxRenderer.sortingOrder, Is.EqualTo(body.sortingOrder + 1));
            Assert.That(fxRenderer.spriteSortPoint, Is.EqualTo(SpriteSortPoint.Pivot));
            Assert.That(fxRenderer.sprite, Is.Null, "공격이 아닐 때 FX는 비어 있어야 한다");
        }

        // ── 방향·타격 시점 ─────────────────────────────────────────────


        [UnityTest, Timeout(30000)]
        public IEnumerator Attack_PlaysDirectionClip_HitsOnceAtContactFrame_ThenReturnsToIdle([ValueSource(nameof(Names))] string name, [NUnit.Framework.Range(0, 7)] int directionIndex)
        {
            var origin = new Vector2(500f, 500f);
            var target = DummyTarget(origin + OffsetFor(directionIndex, 1.0f));
            var boss = SpawnBoss(name, origin, target);
            yield return Settle(boss);
            var dir = Directions[directionIndex];

            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            yield return null;
            var info = boss.Animator.GetCurrentAnimatorStateInfo(0);
            Assert.That(info.IsName("Attack_" + dir), Is.True, $"{name}: 목표가 {dir}쪽이면 Attack_{dir} (실제 해시 {info.shortNameHash})");
            Assert.That(boss.Brain.ActionLocked, Is.True, "공격 중에는 이동·새 요청이 잠긴다");
            Assert.That(boss.Sequence.IsAttacking, Is.True);

            yield return WaitUntil(() => boss.Attacks[0].EndedAt >= 0f, 2f, "공격 끝");
            var attack = boss.Attacks[0];
            var expectedHit = 4f / FpsOf(name);
            var hitDelay = attack.HitTimes[0] - attack.StartedAt;
            var duration = attack.EndedAt - attack.StartedAt;
            Debug.Log($"[BossAttack] {name} {dir} hits={attack.HitTimes.Count} hitDelay={hitDelay:F3}s(기대 {expectedHit:F3}) " +
                      $"duration={duration:F3}s(기대 {8f / FpsOf(name):F3}) bodyAtHit={attack.BodySpriteAtHit} fxAtHit={attack.FxSpriteAtHit}");
            Assert.That(attack.HitTimes.Count, Is.EqualTo(1), "공격 한 번에 피해 신호는 정확히 한 번");
            Assert.That(attack.EndedWithHit, Is.True);
            Assert.That(hitDelay, Is.EqualTo(expectedHit).Within(0.09f), "타격 프레임 시각");
            Assert.That(hitDelay, Is.GreaterThan(expectedHit - 0.03f), "타격이 4번 프레임보다 이르면 안 된다");
            Assert.That(duration, Is.EqualTo(8f / FpsOf(name)).Within(0.09f), "클립 길이만큼 지속");

            // 타격 순간 몸체·FX가 같은 방향의 타격 부근(3~5) 프레임이어야 한다(애니메이터와 타이머의 한 프레임 오차 허용).
            var prefix = $"{CharacterOf(name)}_attack_8dir_{dir}_";
            Assert.That(attack.BodySpriteAtHit, Does.StartWith(prefix), "몸체 방향");
            var bodyFrame = int.Parse(attack.BodySpriteAtHit.Substring(prefix.Length));
            Assert.That(bodyFrame, Is.InRange(3, 5));
            Assert.That(attack.FxSpriteAtHit, Does.StartWith($"{CharacterOf(name)}_attack_fx_8dir_{dir}_"), "FX가 같은 방향·같은 시점에 보여야 한다");

            yield return null;
            yield return null;
            Assert.That(boss.Brain.ActionLocked, Is.False, "끝나면 잠금 해제");
            Assert.That(boss.Sequence.IsAttacking, Is.False);
            Assert.That(boss.Animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_" + dir), Is.True, "끝나면 같은 방향 대기로 복귀 (clip=" + (boss.Animator.GetCurrentAnimatorClipInfo(0).Length > 0 ? boss.Animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : "none") + ", oneShot=" + boss.Animator.GetComponent<EnemyAnimator2D>().IsPlayingOneShot + ", t=" + Time.time + ", dir=" + dir + ", name=" + name + ")");
            Assert.That(boss.Fx.sprite, Is.Null, "공격이 끝나면 FX 스프라이트가 비어야 한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Attack_StopsMovementDuringMotion_ThenResumesChasing([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var target = DummyTarget(origin + new Vector2(1.0f, 0f));
            var boss = SpawnBoss(name, origin, target);
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");

            // 공격 중에 목표를 멀리 보낸다. 모션이 끝날 때까지 보스는 제자리에 있어야 한다.
            target.position = origin + new Vector2(12f, 0f);
            var startPosition = boss.Object.transform.position;
            var maxDrift = 0f;
            while (boss.Sequence.IsAttacking)
            {
                maxDrift = Mathf.Max(maxDrift, Vector2.Distance(startPosition, boss.Object.transform.position));
                yield return null;
            }

            Debug.Log($"[BossAttack] {name} 공격 중 최대 이동 {maxDrift:F4}");
            Assert.That(maxDrift, Is.LessThan(0.01f), "공격 모션 중에는 이동하지 않는다");

            var before = boss.Object.transform.position;
            yield return WaitRealtime(0.5f);
            Assert.That(Vector2.Distance(before, boss.Object.transform.position), Is.GreaterThan(0.1f), "모션이 끝나면 다시 추적한다");
        }

        // ── 취소·정리 ───────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Cancel_Death_BeforeContactFrame_NoHitAndUnlocked([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(1f, 0f)));
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            yield return WaitRealtime(0.08f);
            Assert.That(boss.Attacks[0].HitTimes, Is.Empty, "아직 타격 전");

            Assert.That(boss.Lifecycle.ApplyDamage(1e9f), Is.True);
            yield return WaitRealtime(0.8f);
            Assert.That(boss.Attacks[0].HitTimes, Is.Empty, "타격 전에 죽으면 피해가 없다");
            Assert.That(boss.Sequence.IsAttacking, Is.False);
            Assert.That(boss.Brain.ActionLocked, Is.False);
            Assert.That(boss.Attacks.Count, Is.EqualTo(1), "죽은 뒤 새 공격이 시작되면 안 된다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Cancel_Disable_BeforeContactFrame_NoHitAndUnlocked([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(1f, 0f)));
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            yield return WaitRealtime(0.05f);
            boss.Sequence.enabled = false;
            Assert.That(boss.Sequence.IsAttacking, Is.False, "비활성이면 즉시 취소");
            Assert.That(boss.Brain.ActionLocked, Is.False);
            Assert.That(boss.Animator.GetComponent<EnemyAnimator2D>().IsPlayingOneShot, Is.False, "모션도 취소");
            yield return WaitRealtime(0.8f);
            Assert.That(boss.Attacks[0].HitTimes, Is.Empty);
            Assert.That(boss.Attacks.Count, Is.EqualTo(1), "꺼진 동안은 새 공격을 시작하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Cancel_DestroyedMidAttack_NoHitNoException([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(1f, 0f)));
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            var attack = boss.Attacks[0];
            Object.Destroy(boss.Object);
            yield return WaitRealtime(0.6f);
            Assert.That(attack.HitTimes, Is.Empty, "새 런 정리처럼 파괴되면 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesTimerAndMotion_HitOnceAfterResume([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var boss = SpawnBoss(name, origin, DummyTarget(origin + new Vector2(1f, 0f)));
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            yield return WaitRealtime(0.06f);
            Assert.That(boss.Attacks[0].HitTimes, Is.Empty);

            Time.timeScale = 0f;
            var spriteBefore = boss.Body.sprite;
            yield return WaitRealtime(0.7f); // 타격 시각을 한참 지나는 실시간
            Assert.That(boss.Attacks[0].HitTimes, Is.Empty, "일시정지 중에는 피해 신호가 없다");
            Assert.That(boss.Sequence.IsAttacking, Is.True, "일시정지는 공격을 취소하지 않는다");
            Assert.That(boss.Body.sprite, Is.SameAs(spriteBefore), "일시정지 중 애니메이션도 멈춘다");

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Attacks[0].EndedAt >= 0f, 2f, "재개 후 공격 끝");
            Assert.That(boss.Attacks[0].HitTimes.Count, Is.EqualTo(1), "재개 후 정확히 한 번");
        }

        // ── 실제 플레이어 피해 ─────────────────────────────────────────

        private GameObject CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var player = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(player);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = StateOf(player);
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        private static Component StateOf(GameObject player) =>
            player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private static float HpOf(GameObject player)
        {
            var state = StateOf(player);
            return (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RealPlayer_TakesBossDamageOnceAtContactFrame_NotAtRequest([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var player = CreatePlayer(origin + new Vector2(1f, 0f));
            var boss = SpawnBoss(name, origin, player.transform);
            yield return Settle(boss);
            var damage = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset").Enemy.AttackDamage;
            var hpBefore = HpOf(player);

            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "공격 요청 순간에는 피해가 없다(예전에는 여기서 즉시 들어갔다)");
            yield return WaitRealtime(1f / FpsOf(name));
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "타격 프레임 전에는 피해가 없다");

            yield return WaitUntil(() => boss.Attacks[0].EndedAt >= 0f, 2f, "공격 끝");
            var drop = hpBefore - HpOf(player);
            Debug.Log($"[BossAttack] {name} 플레이어 피해 {drop} (기대 {damage})");
            Assert.That(drop, Is.EqualTo(damage).Within(0.001f), "한 번의 공격에 AttackDamage 한 번만");
            Assert.That(DamageCountOf(boss), Is.EqualTo(1), "실제로 들어간 피해만큼 DamageCount");
        }

        private static int DamageCountOf(Boss boss)
        {
            var adapter = boss.Object.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossMeleeDamageAdapter");
            return (int)adapter.GetType().GetProperty("DamageCount").GetValue(adapter);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RealPlayer_InSoulForm_TakesNoDamage_AndDamageCountStaysZero([ValueSource(nameof(Names))] string name)
        {
            // 영혼 상태 플레이어는 TakeDamage가 false를 돌려준다(빙의 직후 무적도 같은 경로). HP와 DamageCount가 모두 그대로여야 한다.
            var origin = new Vector2(500f, 500f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var player = Object.Instantiate(prefab, origin + new Vector2(1f, 0f), Quaternion.identity);
            spawned.Add(player);
            var state = StateOf(player);
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            var hpBefore = HpOf(player);
            var boss = SpawnBoss(name, origin, player.transform);
            yield return Settle(boss);
            yield return WaitUntil(() => boss.Attacks.Count > 0 && boss.Attacks[0].EndedAt >= 0f, 3f, "공격 끝");
            Assert.That(boss.Attacks[0].HitTimes.Count, Is.EqualTo(1), "타격 신호는 나간다");
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "HP 그대로");
            Assert.That(DamageCountOf(boss), Is.EqualTo(0), "들어가지 않은 피해는 DamageCount에 세지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RealPlayer_LeavesRangeBeforeContactFrame_TakesNoDamage([ValueSource(nameof(Names))] string name)
        {
            var origin = new Vector2(500f, 500f);
            var player = CreatePlayer(origin + new Vector2(1f, 0f));
            var boss = SpawnBoss(name, origin, player.transform);
            yield return Settle(boss);
            var hpBefore = HpOf(player);
            yield return WaitUntil(() => boss.Attacks.Count > 0, 2f, "공격 시작");
            player.transform.position = origin + new Vector2(15f, 0f);
            yield return WaitUntil(() => boss.Attacks[0].EndedAt >= 0f, 2f, "공격 끝");
            Assert.That(boss.Attacks[0].HitTimes.Count, Is.EqualTo(1), "타격 신호 자체는 한 번 나간다");
            Assert.That(HpOf(player), Is.EqualTo(hpBefore), "타격 순간 사거리 밖이면 피해가 없다");
        }
    }
}
#endif
