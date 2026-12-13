#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 3종 프리팹의 외형(PR #186: Visual 자식의 스프라이트·Animator·틴트·정렬 기준·크기·위치)을 숫자로 확인한다.
    /// 코드·충돌체·정의는 보지 않고, 외형 때문에 바뀔 수 있는 것(충돌체와 눈에 보이는 몸의 위치·크기 관계, 대기·걷기 상태 전환)만 본다.
    /// 측정값은 [BossVisual] 접두어로 Console에 남긴다.
    /// </summary>
    public sealed class BossVisualPlayModeTests
    {
        private const string Folder = "Assets/_Project/Prefabs/Bosses/";
        private static readonly string[] Names = { "Boss_Mid1", "Boss_Mid2", "Boss_Final" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        // 눈에 보이는 몸이 충돌체와 이만큼 이상 어긋나면 실패로 본다(충돌체 높이 대비 중심 차이, 렌더/충돌체 크기 비율 범위).
        private const float MaxCenterOffsetOverColliderHeight = 0.5f;
        private const float MinRenderToColliderRatio = 0.5f;
        // 충돌체를 보이는 몸의 약 70%로 맞춘 뒤(#247)에는 렌더 폭/충돌체 폭이 약 1.4~1.5라 상한을 3 → 2로 좁혔다(의도 유지: 충돌체와 몸이 크게 어긋나면 실패).
        private const float MaxRenderToColliderRatio = 2f;

        private GameObject instance;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (instance != null) Object.Destroy(instance);
            instance = null;
        }

        private GameObject Spawn(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + name + ".prefab");
            Assert.That(prefab, Is.Not.Null, name);
            instance = Object.Instantiate(prefab, new Vector3(500f, 500f, 0f), Quaternion.identity);
            // 이동·패턴 AI가 속도나 위치를 덮어쓰지 않도록 끄고, 외형만 본다.
            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour is EnemyBrain2D || behaviour.GetType().Name == "BossPatternController"
                    || behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence")
                {
                    behaviour.enabled = false;
                }
            }

            Physics2D.SyncTransforms();
            return instance;
        }

        private static SpriteRenderer VisualOf(GameObject root) => root.GetComponentInChildren<SpriteRenderer>(true);

        [Test]
        public void VisualSettings_AreWhiteTintPivotSortAndHaveController([ValueSource(nameof(Names))] string name)
        {
            var root = Spawn(name);
            var renderer = VisualOf(root);
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.color, Is.EqualTo(Color.white), "틴트는 흰색(아트 원색)이어야 한다");
            Assert.That(renderer.spriteSortPoint, Is.EqualTo(SpriteSortPoint.Pivot), "정렬 기준은 Pivot(발)이어야 한다");
            Assert.That(renderer.sprite, Is.Not.Null);

            var animator = renderer.GetComponent<Animator>();
            Assert.That(animator, Is.Not.Null);
            Assert.That(animator.runtimeAnimatorController, Is.Not.Null, "Animator Controller가 연결돼야 한다");
            Assert.That(renderer.GetComponent<EnemyAnimator2D>(), Is.Not.Null);

            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            Assert.That(root.transform.localScale.x, Is.EqualTo(definition.SizeScale).Within(0.0001f), "루트 스케일(2·2·3)은 그대로여야 한다");
            Assert.That(root.GetComponent<EnemyStatusEffects>(), Is.Not.Null, "상태이상 컴포넌트가 남아 있어야 한다");
            Assert.That(root.GetComponent<EnemyLifecycle2D>(), Is.Not.Null);
            Debug.Log($"[BossVisual] {name} tint={renderer.color} sortPoint={renderer.spriteSortPoint} " +
                      $"sortingLayer={renderer.sortingLayerName} order={renderer.sortingOrder} " +
                      $"controller={animator.runtimeAnimatorController.name} visualScale={renderer.transform.localScale} " +
                      $"visualLocalPos={renderer.transform.localPosition} rootScale={root.transform.localScale}");
        }

        [Test]
        public void Animator_HasIdleAndWalkForAllEightDirections([ValueSource(nameof(Names))] string name)
        {
            var animator = VisualOf(Spawn(name)).GetComponent<Animator>();
            foreach (var prefix in new[] { "Idle_", "Walk_" })
            {
                foreach (var direction in Directions)
                {
                    Assert.That(animator.HasState(0, Animator.StringToHash(prefix + direction)), Is.True, name + " " + prefix + direction);
                }
            }
        }

        [UnityTest]
        public IEnumerator Animator_SwitchesBetweenWalkAndIdle([ValueSource(nameof(Names))] string name)
        {
            var root = Spawn(name);
            var animator = VisualOf(root).GetComponent<Animator>();
            var body = root.GetComponent<Rigidbody2D>();
            yield return null;
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_S"), Is.True, "처음에는 Idle_S");

            body.linearVelocity = new Vector2(2f, 0f);
            yield return null;
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk_E"), Is.True, "+x로 움직이면 Walk_E");

            // 걷기 애니메이션이 실제로 프레임을 넘기는지(스프라이트가 바뀌는지) 본다.
            var seen = new System.Collections.Generic.HashSet<Sprite>();
            float end = Time.realtimeSinceStartup + 2f;
            var renderer = VisualOf(root);
            while (Time.realtimeSinceStartup < end && seen.Count < 2)
            {
                body.linearVelocity = new Vector2(2f, 0f);
                seen.Add(renderer.sprite);
                yield return null;
            }

            Assert.That(seen.Count, Is.GreaterThan(1), "걷는 동안 스프라이트가 바뀌어야 한다");

            body.linearVelocity = Vector2.zero;
            yield return null;
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle_E"), Is.True, "멈추면 마지막 방향 Idle_E");

            body.linearVelocity = new Vector2(0f, 2f);
            yield return null;
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Walk_N"), Is.True, "+y로 움직이면 Walk_N");
        }

        [UnityTest]
        public IEnumerator RenderedBody_MatchesColliderCenterAndSize([ValueSource(nameof(Names))] string name)
        {
            var root = Spawn(name);
            yield return null;
            Physics2D.SyncTransforms();
            var renderer = VisualOf(root);
            var collider = root.GetComponent<Collider2D>();
            var canvas = renderer.bounds; // 투명 여백을 포함한 스프라이트 캔버스 경계
            var hit = collider.bounds;
            var render = OpaqueWorldBounds(renderer); // 실제로 그려지는(알파 > 0.1) 몸 경계

            float centerDx = render.center.x - hit.center.x;
            float centerDy = render.center.y - hit.center.y;
            float centerOffset = Mathf.Sqrt(centerDx * centerDx + centerDy * centerDy);
            float heightRatio = render.size.y / hit.size.y;
            float widthRatio = render.size.x / hit.size.x;
            var sprite = renderer.sprite;
            float pivotY = renderer.transform.position.y; // Pivot 정렬이므로 이 높이가 정렬 기준점이다
            Debug.Log($"[BossVisual] {name} body(center={render.center} size={render.size} min.y={render.min.y:F3} max.y={render.max.y:F3}) " +
                      $"canvas(size={canvas.size}) collider(center={hit.center} size={hit.size} min.y={hit.min.y:F3} max.y={hit.max.y:F3}) " +
                      $"centerOffset=({centerDx:F3},{centerDy:F3}) dist={centerOffset:F3} " +
                      $"sizeRatio w={widthRatio:F2} h={heightRatio:F2} sortPointY-colliderBottomY={pivotY - hit.min.y:F3} " +
                      $"sprite={sprite.name} spritePivotNorm=({sprite.pivot.x / sprite.rect.width:F2},{sprite.pivot.y / sprite.rect.height:F2})");

            Assert.That(centerOffset, Is.LessThan(hit.size.y * MaxCenterOffsetOverColliderHeight),
                "눈에 보이는 몸 중심이 충돌체 중심에서 크게 벗어났다");
            Assert.That(heightRatio, Is.InRange(MinRenderToColliderRatio, MaxRenderToColliderRatio), "렌더/충돌체 높이 비율");
            Assert.That(widthRatio, Is.InRange(MinRenderToColliderRatio, MaxRenderToColliderRatio), "렌더/충돌체 너비 비율");
        }

        // 스프라이트 PNG 원본에서 알파 > 0.1인 픽셀의 경계를 월드 좌표로 바꾼다(텍스처가 Read/Write가 아니어도 파일에서 직접 읽는다).
        private static Bounds OpaqueWorldBounds(SpriteRenderer renderer)
        {
            var sprite = renderer.sprite;
            var path = AssetDatabase.GetAssetPath(sprite.texture);
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(ImageConversion.LoadImage(image, System.IO.File.ReadAllBytes(path)), Is.True, path);
            Assert.That(image.width, Is.EqualTo(sprite.texture.width), "원본 PNG와 임포트된 텍스처 크기가 같아야 한다");
            var rect = sprite.textureRect;
            int x0 = (int)rect.x, y0 = (int)rect.y, w = (int)rect.width, h = (int)rect.height;
            var pixels = image.GetPixels32();
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (pixels[(y0 + y) * image.width + x0 + x].a <= 25) continue;
                    minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                }
            }

            Object.DestroyImmediate(image);
            Assert.That(maxX, Is.GreaterThanOrEqualTo(0), "스프라이트가 완전히 투명하다");
            var pivot = sprite.pivot;
            var ppu = sprite.pixelsPerUnit;
            var low = renderer.transform.TransformPoint(new Vector3((minX - pivot.x) / ppu, (minY - pivot.y) / ppu, 0f));
            var high = renderer.transform.TransformPoint(new Vector3((maxX + 1 - pivot.x) / ppu, (maxY + 1 - pivot.y) / ppu, 0f));
            var result = new Bounds(low, Vector3.zero);
            result.Encapsulate(high);
            return result;
        }

        [Test]
        public void FootSort_LowerBossIsDrawnInFrontOfHigherEnemy()
        {
            // Pivot 정렬이면 정렬 기준점의 y가 작은(화면 아래) 쪽이 앞에 그려진다. 보스 발 위치가 위에 있는 적보다 뒤로 가지 않는지 본다.
            var root = Spawn("Boss_Final");
            var bossRenderer = VisualOf(root);
            Assert.That(bossRenderer.spriteSortPoint, Is.EqualTo(SpriteSortPoint.Pivot));
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var enemy = Object.Instantiate(enemyPrefab, root.transform.position + new Vector3(0f, 3f, 0f), Quaternion.identity);
            try
            {
                var enemyRenderer = enemy.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(bossRenderer.sortingLayerID, Is.EqualTo(enemyRenderer.sortingLayerID), "같은 Sorting Layer여야 높이로 비교된다");
                Assert.That(bossRenderer.sortingOrder, Is.EqualTo(enemyRenderer.sortingOrder), "같은 Order여야 정렬 기준점 높이로 비교된다");
                float bossSortY = bossRenderer.transform.position.y;
                float enemySortY = enemyRenderer.spriteSortPoint == SpriteSortPoint.Pivot
                    ? enemyRenderer.transform.position.y
                    : enemyRenderer.bounds.center.y;
                Debug.Log($"[BossVisual] sortY boss={bossSortY:F3} enemyAbove={enemySortY:F3} (작은 y가 앞)");
                Assert.That(bossSortY, Is.LessThan(enemySortY), "보스 정렬 기준이 위에 있는 적보다 아래여야 보스가 앞에 그려진다");
            }
            finally
            {
                Object.Destroy(enemy);
            }
        }

        [Test]
        public void CollidersAndDefinitions_AreUnchangedByVisual([ValueSource(nameof(Names))] string name)
        {
            var root = Spawn(name);
            var box = root.GetComponent<BoxCollider2D>();
            Assert.That(box, Is.Not.Null);
            // 충돌체는 보이는 몸통의 약 70%로 키웠다(#247, 월드 2.6/2.7/4.0). 외형(Visual) 때문에 바뀌지 않는다는 의도는 그대로, 기대 크기만 새 목표로 갱신.
            var expectedWorld = name == "Boss_Mid1" ? 2.6f : name == "Boss_Mid2" ? 2.7f : 4.0f;
            Assert.That(box.size.x * root.transform.lossyScale.x, Is.EqualTo(expectedWorld).Within(0.001f));
            Assert.That(box.offset, Is.EqualTo(Vector2.zero));
            var health = root.GetComponent<EnemyLifecycle2D>();
            Assert.That(health.Definition, Is.Not.Null);
            var status = root.GetComponent<EnemyStatusEffects>();
            Assert.That(status.ImmuneToStun && status.ImmuneToKnockback, Is.True, "보스는 기절·밀쳐내기 면역");
        }
    }
}
#endif
