using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>
    /// 적의 이동·사망 상태를 8방향 Animator 상태(Idle_S, Walk_NW, Death_E, Corpse_N …)로 옮긴다.
    /// SpriteRenderer와 같은 오브젝트에 두며, 이동은 부모(또는 같은 오브젝트)의 Rigidbody2D 속도로 판단한다.
    /// Animator는 Scaled Time이라 timeScale 0에서 애니메이션과 Death→Corpse 전환도 함께 멈춘다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator))]
    public sealed class EnemyAnimator2D : MonoBehaviour
    {
        // 행 순서는 아트 시트와 같다: S, SW, W, NW, N, NE, E, SE.
        private static readonly string[] DirectionNames = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        [SerializeField, Min(0f), Tooltip("이 속도(유닛/초) 이상이면 이동 중으로 본다.")]
        private float moveThreshold = 0.05f;

        private Animator animator;
        private Rigidbody2D body;
        private EnemyHealth health;
        private EnemyBrain2D brain;
        private int direction;
        private int currentState;
        private bool dying;
        private bool corpseShown;
        private bool subscribed;
        private bool oneShotActive;
        private float oneShotRemaining;
        private int oneShotStartFrame;

        /// <summary>PlayOneShot으로 시작한 일회성 상태(공격·패턴 등)가 재생 중인지. 이동·대기 전환은 이 동안 멈춘다.</summary>
        public bool IsPlayingOneShot => oneShotActive;

        public int DirectionIndex => direction;
        public bool IsDying => dying;
        public bool ShowingCorpse => corpseShown;

        public static string DirectionName(int index) => DirectionNames[((index % 8) + 8) % 8];

        /// <summary>벡터를 8방향 행 번호(S=0, SW=1, W=2, NW=3, N=4, NE=5, E=6, SE=7)로 바꾼다.</summary>
        public static int DirectionFromVector(Vector2 vector)
        {
            var angle = Mathf.Atan2(vector.y, vector.x) * Mathf.Rad2Deg;
            var steps = Mathf.RoundToInt(Mathf.Repeat(-90f - angle, 360f) / 45f);
            return steps % 8;
        }

        private void Awake()
        {
            ResolveComponents();
        }

        private void OnEnable()
        {
            ResolveComponents();
            if (health != null && !subscribed)
            {
                health.Died += OnDied;
                subscribed = true;
            }

            // 켜지기 전에 시작한 일회성 상태(보스 등장 등)는 덮어쓰지 않는다.
            if (!dying && !oneShotActive)
            {
                Play("Idle_");
            }
        }

        private void OnDisable()
        {
            oneShotActive = false;
            if (health != null && subscribed)
            {
                health.Died -= OnDied;
                subscribed = false;
            }
        }

        private void Update()
        {
            if (dying)
            {
                UpdateDeath();
                return;
            }

            if (oneShotActive)
            {
                if (oneShotStartFrame != Time.frameCount)
                    oneShotRemaining -= Time.deltaTime * (brain != null ? brain.ActionTimeScale : 1f);
                if (oneShotRemaining > 0f)
                {
                    return;
                }

                oneShotActive = false;
                currentState = 0; // 같은 이름의 대기·걷기 상태로 돌아갈 때 다시 재생하게 한다.
            }

            UpdateLocomotion();
        }

        private void UpdateLocomotion()
        {
            var velocity = body == null ? Vector2.zero : body.linearVelocity;
            var moving = velocity.sqrMagnitude >= moveThreshold * moveThreshold;
            if (moving)
            {
                direction = DirectionFromVector(velocity);
            }
            else if (brain != null && brain.State == EnemyAiState.Attacking && brain.Target != null)
            {
                // Visual 자식은 몸 중심 보정으로 루트에서 내려가 있을 수 있어(보스) 방향은 루트(브레인) 위치 기준으로 구한다.
                var toTarget = (Vector2)(brain.Target.position - brain.transform.position);
                if (toTarget.sqrMagnitude > 0.0001f)
                {
                    direction = DirectionFromVector(toTarget);
                }
            }

            Play(moving ? "Walk_" : "Idle_");
        }

        private void UpdateDeath()
        {
            if (corpseShown)
            {
                return;
            }

            var info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.shortNameHash == currentState && info.normalizedTime >= 1f)
            {
                corpseShown = true;
                Play("Corpse_");
            }
        }

        /// <summary>
        /// 일회성 상태(prefix + 방향 이름, 예: Attack_NE)를 처음부터 재생하고 duration초 동안 이동·대기 전환을 멈춘다.
        /// 사망 중이거나 그 상태가 컨트롤러에 없으면 false를 반환하고 아무것도 바꾸지 않는다. 방향은 이 호출로 고정된다.
        /// </summary>
        public bool PlayOneShot(string prefix, int directionIndex, float duration)
        {
            ResolveComponents();
            var index = ((directionIndex % 8) + 8) % 8;
            var hash = Animator.StringToHash(prefix + DirectionNames[index]);
            if (dying || animator == null || !animator.HasState(0, hash))
            {
                return false;
            }

            direction = index;
            currentState = hash;
            oneShotActive = duration > 0f;
            oneShotRemaining = duration;
            oneShotStartFrame = Time.frameCount;
            animator.Play(hash, 0, 0f);
            animator.Update(0f);
            return true;
        }

        /// <summary>진행 중인 일회성 상태를 끝내고 다음 Update에서 이동·대기로 돌아간다.</summary>
        public void CancelOneShot()
        {
            if (!oneShotActive)
            {
                return;
            }

            oneShotActive = false;
            currentState = 0;
        }

        private void OnDied(EnemyDeathInfo _)
        {
            oneShotActive = false;
            dying = true;
            corpseShown = false;
            Play("Death_");
        }

        private void Play(string prefix)
        {
            var hash = Animator.StringToHash(prefix + DirectionNames[direction]);
            if (hash == currentState || animator == null || !animator.HasState(0, hash))
            {
                return;
            }

            currentState = hash;
            animator.Play(hash, 0, 0f);
            // 같은 프레임에 상태 정보를 읽어도 새 상태를 가리키도록 즉시 반영한다.
            animator.Update(0f);
        }

        private void ResolveComponents()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (body == null) body = GetComponentInParent<Rigidbody2D>();
            if (health == null) health = GetComponentInParent<EnemyHealth>();
            if (brain == null) brain = GetComponentInParent<EnemyBrain2D>();
        }
    }
}
