using System.Text;
using SoulShift.Bosses;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 등장·연출 미리보기 테스트 씬(BossPreviewTest) 전용 컨트롤러. Play 중 Game 창 왼쪽 위 패널(IMGUI)에서
    /// 보스 3종과 등장 방향 8종을 골라 화면 가운데에 실제 보스 프리팹을 새로 만들고 실제 BossEntrance 경로로 등장을 재생한다.
    /// 재생 속도(1×·0.5×·0.25×·0.1×)와 일시정지·한 프레임 앞으로를 Time.timeScale로 제어하며, 이미 있는 연출(피격·사망·돌진 FX·걸음 먼지)을 호출하는 버튼도 있다.
    /// 게임 진행 요소(BossDirector·보상·적 생성)는 쓰지 않고, 게임 코드는 수정하지 않는다. 목표가 없어 보스는 등장 뒤 제자리에 있고 패턴은 꺼 둔다.
    /// 컴포넌트가 꺼지거나 파괴되면 Time.timeScale을 1로 되돌리고 만든 보스·FX를 지운다. IMGUI는 timeScale 0에서도 반응한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossPreviewController : MonoBehaviour
    {
        public static readonly string[] BossLabels = { "집행관 (Mid1)", "감찰관 (Mid2)", "사냥꾼 (Final)" };
        public static readonly string[] DirectionLabels = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };
        public static readonly float[] Speeds = { 1f, 0.5f, 0.25f, 0.1f };
        public static readonly string[] SpeedLabels = { "1×", "0.5×", "0.25×", "0.1×" };

        // 행 순서(S, SW, W, NW, N, NE, E, SE)에 맞는 단위 방향. EnemyAnimator2D.DirectionFromVector가 같은 행을 고른다.
        private static readonly Vector2[] DirectionVectors =
        {
            new Vector2(0f, -1f), new Vector2(-1f, -1f).normalized, new Vector2(-1f, 0f), new Vector2(-1f, 1f).normalized,
            new Vector2(0f, 1f), new Vector2(1f, 1f).normalized, new Vector2(1f, 0f), new Vector2(1f, -1f).normalized,
        };

        // 한 프레임 앞으로: 등장 시트 한 칸(12FPS)만큼 게임 시간을 흘린 뒤 다시 멈춘다(근사, 프레임 단위 오차 있음).
        private const float StepSeconds = 1f / 12f;

        [SerializeField, Tooltip("Boss_Mid1, Boss_Mid2, Boss_Final 프리팹(이 순서)")]
        private GameObject[] bossPrefabs = new GameObject[3];

        [SerializeField, Tooltip("위 프리팹과 같은 순서의 BossDefinition(적 정의를 적용하기 위해 필요)")]
        private BossDefinition[] bossDefinitions = new BossDefinition[3];

        [SerializeField, Range(1f, 3f), Tooltip("패널 글자·버튼 확대 배율")]
        private float uiScale = 1.5f;

        private int bossIndex;
        private int directionIndex = 6; // E
        private int speedIndex;
        private bool paused;
        private float stepRemaining;
        private GameObject boss;
        private EnemyLifecycle2D lifecycle;
        private BossEntrance entrance;
        private EnemyAnimator2D animator;
        private SpriteRenderer bodyRenderer;
        private float elapsed;
        private string message = "[등장 재생]을 눌러 보세요.";

        public int BossIndex => bossIndex;
        public int DirectionIndex => directionIndex;
        public int SpeedIndex => speedIndex;
        public bool Paused => paused;
        public GameObject CurrentBoss => boss;
        public float Elapsed => elapsed;
        public string Message => message;

        public void Configure(GameObject[] prefabs, BossDefinition[] definitions)
        {
            bossPrefabs = prefabs;
            bossDefinitions = definitions;
        }

        private void OnEnable()
        {
            // 켤 때마다 1배속·재생 상태에서 시작한다(꺼졌다 켜져도 이전 일시정지·속도가 남지 않게).
            paused = false;
            stepRemaining = 0f;
            speedIndex = 0;
            Time.timeScale = 1f;
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            DestroyBoss();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        private void Update()
        {
            if (boss != null && entrance != null && entrance.IsPlaying)
            {
                elapsed += Time.deltaTime;
            }

            if (stepRemaining > 0f)
            {
                stepRemaining -= Time.deltaTime;
                if (stepRemaining <= 0f)
                {
                    stepRemaining = 0f;
                    Time.timeScale = 0f;
                    paused = true;
                }
            }
        }

        // ── 동작(버튼과 테스트가 함께 쓴다) ─────────────────────────────

        public void SelectBoss(int index) => bossIndex = Mathf.Clamp(index, 0, 2);

        public void SelectDirection(int index) => directionIndex = ((index % 8) + 8) % 8;

        public void SetSpeed(int index)
        {
            speedIndex = Mathf.Clamp(index, 0, Speeds.Length - 1);
            if (!paused)
            {
                Time.timeScale = Speeds[speedIndex];
            }
        }

        public void TogglePause()
        {
            paused = !paused;
            stepRemaining = 0f;
            Time.timeScale = paused ? 0f : Speeds[speedIndex];
        }

        /// <summary>일시정지 중이면 등장 시트 한 칸(1/12초)만큼만 앞으로 간다. 재생 중이면 먼저 일시정지한다.</summary>
        public void StepFrame()
        {
            if (!paused)
            {
                TogglePause();
                return;
            }

            stepRemaining = StepSeconds;
            Time.timeScale = Speeds[speedIndex];
            paused = false;
        }

        /// <summary>선택한 보스를 화면 가운데에 새로 만들고 선택한 방향으로 등장을 재생한다. 이전 보스·FX는 지운다.</summary>
        public bool PlayEntrance()
        {
            DestroyBoss();
            if (bossIndex >= bossPrefabs.Length || bossPrefabs[bossIndex] == null || bossIndex >= bossDefinitions.Length || bossDefinitions[bossIndex] == null)
            {
                message = "보스 프리팹·정의가 연결되지 않았습니다(씬을 다시 만드세요).";
                return false;
            }

            boss = Instantiate(bossPrefabs[bossIndex], transform.position, Quaternion.identity);
            boss.name = "PreviewBoss_" + bossIndex;
            lifecycle = boss.GetComponent<EnemyLifecycle2D>();
            if (lifecycle == null || !lifecycle.Configure(bossDefinitions[bossIndex].Enemy))
            {
                message = "보스 설정을 적용하지 못했습니다.";
                DestroyBoss();
                return false;
            }

            // 미리보기는 등장·개별 연출만 본다. 패턴·일반 공격은 꺼서 보스가 움직이거나 혼자 공격하지 않게 한다.
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
            {
                var n = behaviour.GetType().Name;
                if (n == "BossPatternController" || n == "BossAttackSequence" || n == "BossMeleeDamageAdapter")
                {
                    behaviour.enabled = false;
                }
            }

            entrance = boss.GetComponent<BossEntrance>();
            animator = boss.GetComponentInChildren<EnemyAnimator2D>(true);
            bodyRenderer = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            elapsed = 0f;
            if (entrance == null || !entrance.Begin(DirectionVectors[directionIndex]))
            {
                message = "등장을 시작하지 못했습니다.";
                return false;
            }

            message = $"{BossLabels[bossIndex]} 등장 재생 · 방향 {DirectionLabels[directionIndex]}";
            return true;
        }

        public void Hit()
        {
            if (lifecycle == null) { message = "보스가 없습니다."; return; }
            var applied = lifecycle.ApplyDamage(1f);
            message = applied ? "피격: 피해 1" : "피해 무시(등장 중 무적이거나 이미 죽음)";
        }

        public void Kill()
        {
            if (lifecycle == null) { message = "보스가 없습니다."; return; }
            var applied = lifecycle.ApplyDamage(1e9f);
            message = applied ? "사망 연출 재생" : "피해 무시(등장 중 무적이거나 이미 죽음) — 등장이 끝난 뒤 눌러 주세요";
        }

        public void DashFx(bool launch)
        {
            var fx = boss != null ? boss.GetComponent<BossMovementFx>() : null;
            if (fx == null) { message = "이 보스에는 돌진 FX가 없습니다(사냥꾼만)."; return; }
            var direction = DirectionVectors[directionIndex];
            var played = launch ? fx.PlayDashLaunch(direction) : fx.PlayDashBrake(direction);
            message = played ? (launch ? "돌진 시작 FX" : "돌진 종료 FX") + " · 방향 " + DirectionLabels[directionIndex] : "이 보스에는 돌진 FX가 없습니다.";
        }

        public void StepDust()
        {
            var fx = boss != null ? boss.GetComponent<BossMovementFx>() : null;
            message = fx != null && fx.PlayStepDust() ? "걸음 먼지(집행관)" : "이 보스에는 걸음 먼지가 없습니다(집행관만).";
        }

        public void DestroyBoss()
        {
            if (boss != null)
            {
                Destroy(boss);
            }

            boss = null;
            lifecycle = null;
            entrance = null;
            animator = null;
            bodyRenderer = null;
            foreach (var fx in FindObjectsByType<BossSpriteFx>(FindObjectsSortMode.None))
            {
                if (fx != null) fx.Cancel();
            }
        }

        /// <summary>상태 한 줄(테스트·표시용): 등장 경과, 클립 이름, 프레임 번호, 무적·AI 상태.</summary>
        public string StatusLine()
        {
            if (boss == null)
            {
                return "보스 없음";
            }

            var sb = new StringBuilder();
            sb.Append("등장 ").Append(entrance != null && entrance.IsPlaying ? "재생 중" : "끝남");
            sb.Append($" · 경과 {elapsed:F2}/{BossLifeMotion.EntranceDuration:F2}초");
            sb.Append(" · 클립 ").Append(CurrentClipName());
            sb.Append(" · 프레임 ").Append(CurrentFrameNumber());
            var health = lifecycle != null ? lifecycle.Health : null;
            sb.Append(" · 무적 ").Append(health != null && health.IsInvulnerable ? "ON" : "off");
            var brain = lifecycle != null ? lifecycle.Brain : null;
            sb.Append(" · AI ").Append(brain != null && brain.enabled ? "켜짐" : "정지");
            sb.Append(" · 충돌체 ").Append(boss.GetComponentsInChildren<Collider2D>().Length > 0 && AnyColliderEnabled() ? "켜짐" : "꺼짐");
            sb.Append(" · FX ").Append(FindObjectsByType<BossSpriteFx>(FindObjectsSortMode.None).Length);
            return sb.ToString();
        }

        public string CurrentClipName()
        {
            if (boss == null) return "-";
            var anim = boss.GetComponentInChildren<Animator>();
            var info = anim != null ? anim.GetCurrentAnimatorClipInfo(0) : null;
            return info != null && info.Length > 0 ? info[0].clip.name : "-";
        }

        /// <summary>몸체 스프라이트 이름 끝의 칸 번호(…_{방향}_{n}). 대기 스프라이트 등 번호가 없으면 "-".</summary>
        public string CurrentFrameNumber()
        {
            if (bodyRenderer == null || bodyRenderer.sprite == null) return "-";
            var name = bodyRenderer.sprite.name;
            var cut = name.LastIndexOf('_');
            return cut >= 0 && int.TryParse(name.Substring(cut + 1), out var number) ? number.ToString() : "-";
        }

        private bool AnyColliderEnabled()
        {
            foreach (var collider in boss.GetComponentsInChildren<Collider2D>())
            {
                if (collider.enabled) return true;
            }

            return false;
        }

        // ── IMGUI ───────────────────────────────────────────────────────

        private void OnGUI()
        {
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            GUILayout.BeginArea(new Rect(8, 8, 520, 560), GUI.skin.box);
            GUILayout.Label("보스 등장·연출 미리보기");

            GUILayout.Label("보스");
            bossIndex = GUILayout.Toolbar(bossIndex, BossLabels);
            GUILayout.Label("등장 방향 (행 선택 확인용)");
            directionIndex = GUILayout.SelectionGrid(directionIndex, DirectionLabels, 8);

            if (GUILayout.Button("등장 재생", GUILayout.Height(32))) PlayEntrance();

            GUILayout.Label("재생 속도");
            var newSpeed = GUILayout.Toolbar(speedIndex, SpeedLabels);
            if (newSpeed != speedIndex) SetSpeed(newSpeed);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(paused ? "재개" : "일시정지")) TogglePause();
            if (GUILayout.Button("한 프레임 앞으로 (1/12초)")) StepFrame();
            GUILayout.EndHorizontal();

            GUILayout.Label("개별 연출");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("피격")) Hit();
            if (GUILayout.Button("사망")) Kill();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("돌진 FX 시작")) DashFx(true);
            if (GUILayout.Button("돌진 FX 종료")) DashFx(false);
            if (GUILayout.Button("걸음 먼지")) StepDust();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label(message);
            GUILayout.Label(StatusLine());
            GUILayout.Label($"timeScale {Time.timeScale:F2}" + (paused ? " (일시정지)" : ""));
            GUILayout.EndArea();
            GUI.matrix = previous;
        }
    }
}
