using SoulShift.Core;
using SoulShift.Integration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 보스 공격 VFX(PR #540) 재생 도우미. 보스 패턴 코드는 이 클래스의 정적 메서드 한 줄만 부른다.
    /// 시트가 없으면 아무것도 하지 않고(원래 표시 유지), 판정·속도·타이밍에는 관여하지 않는다.
    /// 규격은 각 패턴 폴더 README(FPS·반복 방식)를 따른다.
    /// </summary>
    public static class BossAttackVfx
    {
        // 시트 이름과 FPS (Assets/_Project/Art/BossSkillVfx/<패턴>/README.md)
        public const string HomingOrb = "HomingOrb_v1";
        public const string HomingOrbHit = "HomingOrb_Hit_v1";
        public const string SpiralBolt = "SpiralBolt_v1";
        public const string SpiralMuzzle = "SpiralBolt_Muzzle_v1";
        public const string BeamTile = "TrackingBeam_Tile_v1";
        public const string BeamOrigin = "TrackingBeam_Origin_v1";
        public const string BeamImpact = "TrackingBeam_Impact_v1";
        public const string WatcherEye = "WatcherEye_v1";
        public const string WatcherBeam = "WatcherEye_Beam_v1";
        public const string WatcherBolt = "WatcherBolt_v2";
        public const string TeleportStrike = "TeleportStrike_v2";
        public const string TeleportOut = "TeleportOut_v1";
        public const string TeleportIn = "TeleportIn_v1";
        public const string CloneSpawn = "ShadowClone_Spawn_v1";
        public const string CloneFade = "ShadowClone_Fade_v1";
        public const string MarchStep = "ChainMarch_Step_v1";
        public const string SlamImpact = "GroundSlam_Impact_v1";
        public const string AbsorbZone = "SoulAbsorb_Zone_v1";

        public const float HomingOrbFps = 12f;
        public const float HomingOrbHitFps = 20f;
        public const float SpiralBoltFps = 12f;
        public const float SpiralMuzzleFps = 20f;
        public const float BeamFps = 16f;
        public const float WatcherEyeFps = 8f;
        public const float WatcherBeamFps = 16f;
        public const float TeleportFps = 20f;
        public const float CloneFps = 16f;
        // 6프레임 충격을 0.5초 유지해 다음 0.25초 충격과 겹쳐 읽히게 한다. 판정 간격은 그대로다.
        public const float MarchStepFps = 12f;
        public const float SlamImpactFps = 20f;
        public const float AbsorbZoneFps = 12f;

        private static readonly System.Collections.Generic.Dictionary<string, Sprite[]> Cache =
            new System.Collections.Generic.Dictionary<string, Sprite[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => Cache.Clear();

        /// <summary>시트의 스프라이트를 이름 끝 번호(_00부터) 순서로 돌려준다. 없으면 빈 배열. 시트마다 한 번만 읽는다.</summary>
        public static Sprite[] LoadSheet(string sheet)
        {
            if (Cache.TryGetValue(sheet, out var cached) && cached.Length > 0 && System.Array.TrueForAll(cached, s => s != null)) return cached;
            // 빈 결과(시트 없음)는 빌드에서만 캐시한다. 에디터에서 시트를 나중에 추가해도 도메인 리로드 없이 보이게 한다.
            if (cached != null && cached.Length == 0 && !Application.isEditor) return cached;

            var sprites = Resources.LoadAll<Sprite>(sheet) ?? new Sprite[0];
            System.Array.Sort(sprites, CompareFrameNames);
            if (sprites.Length > 0 || !Application.isEditor) Cache[sheet] = sprites;
            return sprites;
        }

        // 이름 끝 번호(_00, _1, _10)를 숫자로 비교한다. 자릿수가 달라도(_2 < _10) 프레임 순서가 맞는다. 번호가 없으면 이름순.
        private static int CompareFrameNames(Sprite a, Sprite b)
        {
            var hasA = TryTrailingNumber(a.name, out var numberA);
            var hasB = TryTrailingNumber(b.name, out var numberB);
            if (hasA && hasB && numberA != numberB) return numberA.CompareTo(numberB);
            return string.CompareOrdinal(a.name, b.name);
        }

        private static bool TryTrailingNumber(string name, out int number)
        {
            number = 0;
            var end = name.Length;
            var start = end;
            while (start > 0 && char.IsDigit(name[start - 1])) start--;
            return start < end && int.TryParse(name.Substring(start), out number);
        }

        /// <summary>대상의 그리기 순서(첫 번째 켜진 SpriteRenderer). 없으면 (0, 0).</summary>
        public static void SortOf(GameObject target, out int layerId, out int order)
        {
            layerId = 0;
            order = 0;
            if (target == null) return;
            foreach (var renderer in target.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (renderer.GetComponent<SpriteLoopFx>() != null) continue;
                layerId = renderer.sortingLayerID;
                order = renderer.sortingOrder;
                return;
            }
        }

        /// <summary>
        /// host의 기존 그림을 숨기고 같은 자리에 반복 연출을 붙인다. 시트가 없으면 아무것도 바꾸지 않고 null.
        /// rotationDegrees는 월드 기준이다(+X 기본 그림을 진행 방향으로 돌릴 때).
        /// </summary>
        public static SpriteLoopFx SkinLoop(GameObject host, string sheet, float fps, float rotationDegrees = 0f, int orderOffset = 0)
        {
            if (host == null) return null;
            var frames = LoadSheet(sheet);
            if (frames.Length == 0) return null;

            SortOf(host, out var layerId, out var order);
            var fx = SpriteLoopFx.Attach(host.transform, frames, fps, layerId, order + orderOffset, rotationDegrees);
            if (fx == null) return null;

            foreach (var renderer in host.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.gameObject == fx.gameObject) continue;
                renderer.enabled = false;
            }

            return fx;
        }

        /// <summary>position에서 시트를 한 번 재생하고 스스로 사라진다. 시트가 없으면 null.</summary>
        public static BossSpriteFx PlayOnce(string sheet, float fps, Vector2 position, float rotationDegrees,
            int layerId, int order, Scene scene = default, float scale = 1f)
        {
            if (!CanPlay) return null;
            var fx = BossSpriteFx.Play(LoadSheet(sheet), fps, position, scale, layerId, order, scene);
            if (fx == null) return null;
            if (rotationDegrees != 0f) fx.transform.rotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            // 게임 오버·클리어로 넘어가면 timeScale 0에서 멈춘 채 남지 않게 지운다(새 런 정리는 BossSpriteFx 자신이 한다).
            BossVfxLifetime.Bind(fx.gameObject, null);
            return fx;
        }

        /// <summary>
        /// 새 VFX를 만들어도 되는지. 플레이 중(PLAY·PAUSE)일 때만 true다. 치명 피해로 게임 오버가 이미 확정된 뒤
        /// (호출 스택이 돌아와 소멸 연출을 만드는 경우)에는 false라 결과 화면에 일회성 효과가 남지 않는다.
        /// GameFlow가 없으면(시험·미리보기 씬) true.
        /// </summary>
        public static bool CanPlay
        {
            get
            {
                var flow = GameFlow.Instance;
                return flow == null || flow.State == GameState.Play || flow.State == GameState.Pause;
            }
        }

        /// <summary>sortRef의 그리기 순서 위(+offset)에 한 번 재생한다. sortRef가 없으면 기본 순서.</summary>
        public static BossSpriteFx PlayOnceAbove(string sheet, float fps, Vector2 position, GameObject sortRef,
            int orderOffset = 1, float rotationDegrees = 0f)
        {
            SortOf(sortRef, out var layerId, out var order);
            var scene = sortRef != null ? sortRef.scene : default;
            return PlayOnce(sheet, fps, position, rotationDegrees, layerId, order + orderOffset, scene);
        }

        // ---- 패턴별 한 줄 진입점(보스 코드가 부른다) ----

        /// <summary>유도탄 본체를 반복 재생 그림으로 바꾼다(탄 하나당 한 번).</summary>
        public static void SkinHomingOrb(GameObject projectile) => SkinLoop(projectile, HomingOrb, HomingOrbFps);

        public static void SkinHomingOrbSized(GameObject projectile, float hitRadius) =>
            SkinProjectile(projectile, HomingOrb, hitRadius);

        public static void SkinWatcherShot(GameObject projectile, float hitRadius) =>
            SkinProjectile(projectile, WatcherBolt, hitRadius);

        private static void SkinProjectile(GameObject projectile, string sheet, float hitRadius)
        {
            var fx = SkinLoop(projectile, sheet, HomingOrbFps);
            if (fx == null) return;
            // 셀 지름을 실제 탄 판정 지름에 맞춘다. 잔상은 이동 경로 안내용 장식이다.
            var units = fx.Frames[0].rect.width / fx.Frames[0].pixelsPerUnit;
            fx.transform.localScale *= hitRadius * 2f / Mathf.Max(.01f, units);
            BossProjectileTrailFx.Attach(fx.GetComponent<SpriteRenderer>());
        }

        public static void WatcherMuzzleAt(Vector2 position, GameObject eye) =>
            PlayOnceAbove(HomingOrbHit, HomingOrbHitFps, position, eye);

        public static GameObject TrackingLockAt(Vector2 position, GameObject boss, float width)
        {
            SortOf(boss, out var layer, out var order);
            var fx = PlayOnce(BeamOrigin, BeamFps, position, 0, layer, order + 3,
                boss != null ? boss.scene : default, width / 1.5f);
            return fx != null ? fx.gameObject : null;
        }

        public static void TeleportStrikeAt(Vector2 position, GameObject boss, float radius)
        {
            SortOf(boss, out var layer, out var order);
            PlayOnce(TeleportStrike, 20f, position, 0, layer, order + 1,
                boss != null ? boss.scene : default, FitScale(radius, 4f));
        }

        /// <summary>유도탄이 적중하거나 사라진 좌표에서 Hit를 한 번 재생한다.</summary>
        public static void HomingHit(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(HomingOrbHit, HomingOrbHitFps, position, sortRef);

        /// <summary>나선 탄을 +X 기본 화살촉 그림으로 바꾸고 진행 방향으로 돌린다.</summary>
        public static void SkinSpiralBolt(GameObject projectile, Vector2 direction)
        {
            var degrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            SkinLoop(projectile, SpiralBolt, SpiralBoltFps, degrees);
        }

        public static void SkinSpiralBoltSized(GameObject projectile, Vector2 direction, float hitRadius)
        {
            var degrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            var fx = SkinLoop(projectile, SpiralBolt, SpiralBoltFps, degrees);
            if (fx == null) return;
            var units = fx.Frames[0].rect.width / fx.Frames[0].pixelsPerUnit;
            fx.transform.localScale *= hitRadius * 2f / Mathf.Max(.01f, units);
            BossProjectileTrailFx.AttachHunter(fx.GetComponent<SpriteRenderer>());
        }

        /// <summary>나선 탄막 발사 묶음마다 발사 위치에서 Muzzle을 한 번 재생한다.</summary>
        public static void SpiralMuzzleFlash(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(SpiralMuzzle, SpiralMuzzleFps, position, sortRef);

        /// <summary>지속 VFX(광선·구역)를 즉시 끄고 지운다. null이거나 이미 지워졌어도 안전하다.</summary>
        public static void Stop(GameObject vfx)
        {
            if (vfx == null) return;
            vfx.SetActive(false);
            Object.Destroy(vfx);
        }

        /// <summary>추적 광선이 실제로 발사될 때 발사구·몸통(이음새 없이 반복)·착탄을 시작점→끝점에 맞춰 보인다. 끝낼 때 Stop. 시트가 없으면 null.</summary>
        public static GameObject TrackingBeamBegin(GameObject owner, Vector2 start, Vector2 direction, float length, float width)
        {
            var beam = BossBeamVfx.Begin(owner, BeamTile, BeamOrigin, BeamImpact, BeamFps, start, direction, length, width);
            return beam != null ? beam.gameObject : null;
        }

        public const float WatcherBeamSeconds = 0.3f;

        /// <summary>감시안이 쏠 때 눈에서 조준 방향으로 짧은 광선을 보인다(발사·판정은 기존 투사체 그대로). 길이는 조준 거리(1.5~6유닛).</summary>
        public static void WatcherBeamFlash(GameObject owner, GameObject eye, Vector2 start, Vector2 aim)
        {
            if (aim.sqrMagnitude < 0.0001f) return;
            var length = Mathf.Clamp(aim.magnitude, 1.5f, 6f);
            // owner는 보스다: 마지막 발사 직후 눈이 사라져도(패턴 종료 때 눈이 지워진다) 0.3초 광선은 끝까지 보인다.
            // 그리기 순서만 눈 본체를 기준으로 한다.
            BossBeamVfx.Begin(owner, WatcherBeam, null, null, WatcherBeamFps, start, aim, length, 0.75f, 2, WatcherBeamSeconds, eye);
        }

        /// <summary>감시안 본체를 깜빡임 루프로 바꾼다(임시 도형 교체). 시트가 없으면 null이고 임시 도형이 남는다.</summary>
        public static SpriteLoopFx SkinWatcherEye(GameObject eye) => SkinLoop(eye, WatcherEye, WatcherEyeFps);

        /// <summary>순간이동 출발 좌표에서 위로 빨려 올라가는 연출. 보스 그림 위에 한 번 재생한다.</summary>
        public static void TeleportOutAt(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(TeleportOut, TeleportFps, position, sortRef);

        /// <summary>순간이동 도착 좌표에서 바닥에서 솟아오르는 연출.</summary>
        public static void TeleportInAt(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(TeleportIn, TeleportFps, position, sortRef);

        /// <summary>분신이 생기는 좌표(분신 그림 아래, 바닥의 균열).</summary>
        public static void CloneSpawnAt(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(CloneSpawn, CloneFps, position, sortRef, -1);

        /// <summary>분신이 사라지는 좌표(분신 그림 위).</summary>
        public static void CloneFadeAt(Vector2 position, GameObject sortRef) =>
            PlayOnceAbove(CloneFade, CloneFps, position, sortRef);

        // 셀 크기(월드 유닛). 충격 연출은 판정 반지름의 지름에 맞춰 크기를 조절한다(판정은 바꾸지 않는다).
        private const float MarchStepCellUnits = 4f;
        private const float SlamImpactCellUnits = 8f;
        private const float AbsorbZoneCellUnits = 8f;

        // 판정 지름에 맞춘 배율. 현재 보스 값(내리찍기 반지름 2.5, 철쇄 진군 1)은 범위 안이라 연출 크기 = 판정 크기다.
        // 범위(0.25~3)를 벗어난 값은 그림이 너무 작거나 커 보이지 않게 잘라 낸다(그 경우 연출과 판정 크기가 달라질 수 있다).
        public const float FitScaleMin = 0.25f;
        public const float FitScaleMax = 3f;

        public static float FitScale(float radius, float cellUnits) =>
            Mathf.Clamp(radius * 2f / cellUnits, FitScaleMin, FitScaleMax);

        /// <summary>철쇄 진군 충격 위치에 발밑 충격을 한 번 재생한다. radius는 충격 판정 반지름.</summary>
        public static void MarchStepAt(Vector2 center, GameObject sortRef, float radius)
        {
            SortOf(sortRef, out var layerId, out var order);
            PlayOnce(MarchStep, MarchStepFps, center, 0f, layerId, order + 1,
                sortRef != null ? sortRef.scene : default, FitScale(radius, MarchStepCellUnits));
        }

        /// <summary>내리찍기 타격 중심에 충격을 한 번 재생한다. radius는 타격 판정 반지름.</summary>
        public static void SlamImpactAt(Vector2 center, GameObject sortRef, float radius)
        {
            SortOf(sortRef, out var layerId, out var order);
            PlayOnce(SlamImpact, SlamImpactFps, center, 0f, layerId, order + 1,
                sortRef != null ? sortRef.scene : default, FitScale(radius, SlamImpactCellUnits));
        }

        /// <summary>
        /// 영혼 흡수 구역 중심에서 소용돌이를 반복 재생한다. 크기는 구역 반지름에 맞추고(그림은 판정을 정하지 않는다),
        /// owner(보스)가 사라지거나 새 런이 시작되면 스스로 지워진다. 흡수가 끝나면 Stop. 시트가 없으면 null.
        /// </summary>
        public static GameObject StartAbsorbZone(GameObject owner, Vector2 center, float radius)
        {
            var frames = LoadSheet(AbsorbZone);
            if (frames.Length == 0 || !CanPlay) return null;

            var root = new GameObject("BossAbsorbZoneVfx");
            root.transform.position = center;
            SortOf(owner, out var layerId, out var order);
            // 구역 그림은 보스 몸 아래(바닥 쪽)에 둔다.
            var loop = SpriteLoopFx.Attach(root.transform, frames, AbsorbZoneFps, layerId, order - 2);
            if (loop != null) loop.transform.localScale = Vector3.one * FitScale(radius, AbsorbZoneCellUnits);
            if (owner != null && owner.scene.IsValid() && root.scene != owner.scene)
                SceneManager.MoveGameObjectToScene(root, owner.scene);
            BossVfxLifetime.Bind(root, owner);
            return root;
        }
    }
}
