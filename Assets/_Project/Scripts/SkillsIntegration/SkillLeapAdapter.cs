using SoulShift.Combat;
using SoulShift.Enemies;
using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>C bridge: temporarily yields the existing movement driver; casts the real rigidbody against solid obstacles.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillLeapAdapter : MonoBehaviour, ISkillLeapReceiver, ISkillLeapDestinationResolver
    {
        [SerializeField, Min(.01f)] private float travelSeconds = .4f;
        private AutoSkillSource source;
        private Rigidbody2D body;
        private Behaviour driver;
        private Operation active;
        private PlayerStateController subscribedPlayer;
        private IEnemyStatusEffects enemyStatus;
        private EnemyStatusEffects frozenStatus;
        private PlayerStatusEffects playerStatus;
        private readonly RaycastHit2D[] hits = new RaycastHit2D[32];
        public static SkillLeapAdapter Resolve(AutoSkillSource owner)
        {
            var adapter = owner.GetComponent<SkillLeapAdapter>();
            if (adapter == null) adapter = owner.gameObject.AddComponent<SkillLeapAdapter>();
            adapter.source = owner;
            return adapter;
        }
        public bool TryResolveLeapDestination(Vector2 requested, out Vector2 destination)
        {
            destination = requested;
            if (source == null || !Finite(requested.x) || !Finite(requested.y)) return false;
            body = source.GetComponentInParent<Rigidbody2D>();
            if (body == null || !body.simulated) return false;
            if (source.TryGetPlayableArea(out var area) && !area.Contains(destination)) return false;
            var offset = requested - body.position;
            var distance = offset.magnitude;
            if (distance <= .00001f) return true;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(Physics2D.GetLayerCollisionMask(body.gameObject.layer));
            filter.useTriggers = false;
            var count = body.Cast(offset / distance, filter, hits, distance);
            for (var i = 0; i < count; i++)
                if (hits[i].collider != null && hits[i].collider.attachedRigidbody != body)
                    distance = Mathf.Min(distance, Mathf.Max(0, hits[i].distance - .02f));
            destination = body.position + offset.normalized * distance;
            return distance > .001f;
        }
        public bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation)
        {
            operation = null;
            if (active != null || !isActiveAndEnabled || source == null || !source.CanSimulate || !source.CanMaintainWarning
                || !Finite(destination.x) || !Finite(destination.y) || !Finite(travelSeconds) || travelSeconds <= 0) return false;
            body = source.GetComponentInParent<Rigidbody2D>();
            var player = source.GetComponentInParent<PlayerStateController>();
            enemyStatus = source.GetComponentInParent<IEnemyStatusEffects>();
            frozenStatus = source.GetComponentInParent<EnemyStatusEffects>();
            playerStatus = source.GetComponentInParent<PlayerStatusEffects>();
            driver = (Behaviour)source.GetComponentInParent<PlayerMovement>() ?? source.GetComponentInParent<EnemyBrain2D>();
            if (body == null || !body.simulated || driver == null || !driver.isActiveAndEnabled) return false;
            // Planning is performed before the warning by SeismicDiveSkill. Recheck here for direct callers.
            if (!TryResolveLeapDestination(destination, out var planned)) return false;
            destination = planned;
            if (Vector2.Distance(body.position, destination) <= .001f) return false;
            active = new Operation(this, destination, travelSeconds, player);
            subscribedPlayer = player;
            if (subscribedPlayer != null) subscribedPlayer.FormChanged += OnFormChanged;
            driver.enabled = false;
            body.linearVelocity = Vector2.zero;
            operation = active;
            return true;
        }
        private void FixedUpdate()
        {
            var op = active;
            if (op == null) return;
            if (!Valid(op)) { op.Cancelled = true; Finish(op); return; }
            // 얼림(#418) 중에는 이동과 시간 진행을 멈춘다. 해제되면 남은 거리·시간부터 이어 간다. 기절·밀쳐내기는 Valid가 취소한다.
            if (!source.CanSimulate || IsFrozen) { body.linearVelocity = Vector2.zero; return; }
            var dt = Time.fixedDeltaTime;
            op.Elapsed += dt;
            var next = Vector2.Lerp(op.Start, op.Destination, Mathf.Clamp01(op.Elapsed / op.Duration));
            var offset = next - body.position;
            var distance = offset.magnitude;
            var blocked = false;
            if (distance > .00001f)
            {
                var filter = new ContactFilter2D();
                filter.SetLayerMask(Physics2D.GetLayerCollisionMask(body.gameObject.layer));
                filter.useTriggers = false;
                var count = body.Cast(offset / distance, filter, hits, distance);
                for (var i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (hit.collider == null || hit.collider.attachedRigidbody == body) continue;
                    distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .01f));
                    blocked = true;
                }
                next = body.position + offset.normalized * distance;
            }
            // Sweep first, then commit the actual physics position. No transform teleport/fallback hit.
            body.position = next;
            body.linearVelocity = Vector2.zero;
            // A newly moved obstacle invalidates the announced landing area; cancel without damage.
            if (blocked) { op.Cancelled = true; Finish(op); return; }
            if (op.Elapsed >= op.Duration) op.Landed = true;
        }
        private bool IsFrozen => frozenStatus != null && frozenStatus.IsFrozen;
        private bool Valid(Operation op)
        {
            if (source == null || source.IsTerminal || body == null || !body.simulated) return false;
            if (enemyStatus != null && (enemyStatus.IsStunned || enemyStatus.IsKnockedBack)) return false;
            if (playerStatus != null && (playerStatus.IsStunned || playerStatus.IsKnockedBack)) return false;
            return op.Player == null || (op.Player.Form == op.FormToken
                && op.Player.CurrentBody == op.BodyToken
                && (op.Player.Form == PlayerForm.Soul || op.Player.CurrentHp > 0));
        }
        private void Finish(Operation op)
        {
            if (!ReferenceEquals(active, op)) return;
            active = null;
            if (subscribedPlayer != null) subscribedPlayer.FormChanged -= OnFormChanged;
            subscribedPlayer = null;
            if (body != null) body.linearVelocity = Vector2.zero;
            if (driver != null && source != null && !source.IsTerminal) driver.enabled = true;
        }
        private void OnFormChanged(PlayerForm form)
        {
            if (active != null) { active.Cancelled = true; Finish(active); }
        }
        private void OnDisable() { if (active != null) { active.Cancelled = true; Finish(active); } }
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private sealed class Operation : ISkillLeapOperation
        {
            private readonly SkillLeapAdapter owner;
            public readonly Vector2 Start, Destination;
            public readonly float Duration;
            public readonly PlayerStateController Player;
            public readonly BodyDefinition BodyToken;
            public readonly PlayerForm FormToken;
            public float Elapsed;
            public bool Landed, Cancelled;
            public Operation(SkillLeapAdapter owner, Vector2 destination, float duration, PlayerStateController player)
            {
                this.owner = owner; Start = owner.body.position; Destination = destination;
                Duration = duration; Player = player; BodyToken = player != null ? player.CurrentBody : null;
                FormToken = player != null ? player.Form : PlayerForm.Soul;
            }
            public SkillLeapProgress Advance(float deltaTime, out Vector2 landingPosition)
            {
                landingPosition = owner != null && owner.body != null ? owner.body.position : Start;
                if (Cancelled || owner == null || !owner.Valid(this)) { Cancel(); return SkillLeapProgress.Cancelled; }
                if (!Landed || owner.IsFrozen) return SkillLeapProgress.Pending; // 얼린 동안은 착지 피해도 보류한다
                owner.Finish(this);
                return SkillLeapProgress.Landed;
            }
            public void Cancel() { Cancelled = true; if (owner != null) owner.Finish(this); }
        }
    }
}
