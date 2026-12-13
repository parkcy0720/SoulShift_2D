#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.MapEffects;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Mobs.Tests
{
    /// <summary>
    /// 맵별 잡몹 외형 연결(#560): 실제 Mob_ShadowA 프리팹이 맵 환경 효과 관리자·맵 테마 컨트롤러의 맵에 따라 외형을 바꾸고 원복하는지 본다.
    /// 스프라이트는 Animator가 그리므로 실제로 그려지는 시트 이름까지 확인한다.
    /// </summary>
    public sealed class MobMapLookPlayModeTests
    {
        private const string MobPrefab = "Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab";
        private const string MainScene = "Assets/Scenes/Main.unity";
        private readonly List<GameObject> created = new List<GameObject>();

        private static Type Game(string name) => Type.GetType(name + ", Assembly-CSharp", true);

        // Main을 불러온 시험은 timeScale 0인 장면을 남긴다. 지우지 않으면 뒤에 도는 시험의 게임 시간이 멈춰 연달아 실패한다.
        [UnityTearDown]
        public IEnumerator UnloadMain()
        {
            if (SceneManager.GetActiveScene().path == MainScene)
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            Time.timeScale = 1f;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        private GameObject NewMob(Vector3 position)
        {
            var mob = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefab), position, Quaternion.identity);
            created.Add(mob);
            return mob;
        }

        private MapEffectManager NewHost()
        {
            var hostGo = new GameObject("MapEffectHost Test");
            created.Add(hostGo);
            var host = hostGo.AddComponent(Game("SoulShift.MapEffectsIntegration.MapEffectHost"));
            return (MapEffectManager)host.GetType().GetProperty("Manager").GetValue(host);
        }

        private static Component Look(GameObject mob) => mob.GetComponent(Game("SoulShift.Mobs.MobMapLook"));
        private static MapEffectMap Applied(GameObject mob) => (MapEffectMap)Look(mob).GetType().GetProperty("AppliedMap").GetValue(Look(mob));
        private static Animator AnimatorOf(GameObject mob) => mob.GetComponentInChildren<Animator>(true);
        private static string SheetOf(GameObject mob) => mob.GetComponentInChildren<SpriteRenderer>(true).sprite.texture.name;

        [Test]
        public void PrefabHasLookWiredToAllFourMapsAndKeepsForestAsOriginal()
        {
            var mob = NewMob(new Vector3(80f, 80f));
            Assert.That(Look(mob), Is.Not.Null, "Mob_ShadowA에 MobMapLook이 붙어 있다.");
            var set = new SerializedObject(Look(mob)).FindProperty("set").objectReferenceValue;
            Assert.That(set, Is.Not.Null, "외형 목록이 연결돼 있다.");
            var controllerFor = set.GetType().GetMethod("ControllerFor");
            foreach (var map in new[] { MapEffectMap.Lava, MapEffectMap.Platform, MapEffectMap.FearGraveyard, MapEffectMap.ManaRuins })
                Assert.That(controllerFor.Invoke(set, new object[] { map }), Is.Not.Null, map + " 외형 컨트롤러");

            Assert.That(controllerFor.Invoke(set, new object[] { MapEffectMap.None }), Is.Null, "숲은 프리팹 원래 외형");
            Assert.That(AnimatorOf(mob).runtimeAnimatorController.name, Is.EqualTo("MobShadowA"));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ManagerMapChangesExistingAndNewMobsAndRestoresForest()
        {
            var manager = NewHost();
            var existing = NewMob(new Vector3(80f, 80f));
            yield return null;
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.None));
            Assert.That(SheetOf(existing), Is.EqualTo("mob_shadow_a_walk_8dir"), "숲은 원래 시트");

            manager.SetMap(MapEffectMap.Lava);
            yield return null;
            var spawnedLater = NewMob(new Vector3(81f, 80f));
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.Lava), "이미 있던 잡몹도 바뀐다");
            Assert.That(Applied(spawnedLater), Is.EqualTo(MapEffectMap.Lava), "새로 생긴 잡몹은 바로 그 맵 외형으로 시작한다");
            yield return new WaitForSeconds(.2f);
            Assert.That(SheetOf(existing), Is.EqualTo("mob_lava_walk_8dir"));
            Assert.That(SheetOf(spawnedLater), Is.EqualTo("mob_lava_walk_8dir"));

            var steps = new[]
            {
                (MapEffectMap.Platform, "mob_platform_walk_8dir"),
                (MapEffectMap.FearGraveyard, "mob_graveyard_walk_8dir"),
                (MapEffectMap.ManaRuins, "mob_ruins_walk_8dir"),
            };
            foreach (var step in steps)
            {
                manager.SetMap(step.Item1);
                yield return new WaitForSeconds(.2f);
                Assert.That(SheetOf(existing), Is.EqualTo(step.Item2), step.Item1 + " 외형");
            }

            manager.ClearMap();
            yield return new WaitForSeconds(.2f);
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.None));
            Assert.That(SheetOf(existing), Is.EqualTo("mob_shadow_a_walk_8dir"), "숲으로 돌아오면 잔존 외형이 없다");
            Assert.That(AnimatorOf(existing).runtimeAnimatorController.name, Is.EqualTo("MobShadowA"));
            Assert.That(SheetOf(spawnedLater), Is.EqualTo("mob_shadow_a_walk_8dir"));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator SwappingLookKeepsTheCurrentDirectionState()
        {
            var manager = NewHost();
            var mob = NewMob(new Vector3(80f, 80f));
            yield return null;
            var walkEast = Animator.StringToHash("Walk_E");
            AnimatorOf(mob).Play(walkEast, 0, 0f);
            yield return null;

            manager.SetMap(MapEffectMap.Platform);
            yield return new WaitForSeconds(.2f);
            Assert.That(Applied(mob), Is.EqualTo(MapEffectMap.Platform), "외형이 실제로 바뀌었다(아래 상태 확인이 우연히 통과하지 않게).");
            Assert.That(AnimatorOf(mob).GetCurrentAnimatorStateInfo(0).shortNameHash, Is.EqualTo(walkEast),
                "외형을 바꿔도 재생 중이던 방향 상태를 이어 간다(EnemyAnimator2D가 같은 상태를 다시 재생하지 않기 때문).");
            Assert.That(SheetOf(mob), Is.EqualTo("mob_platform_walk_8dir"));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator ThemeSpreadingHoldsLookUntilItEndsThenChangesAllAndRestoresOnReturn()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(MainScene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var controller = (MonoBehaviour)Object.FindFirstObjectByType(Game("SoulShift.Core.BossMapThemeController"));
            Assert.That(controller, Is.Not.Null, "Main에는 맵 테마 컨트롤러가 있다.");
            var type = controller.GetType();
            bool Transitioning() => (bool)type.GetProperty("IsTransitioning").GetValue(controller);
            void Show(int index) => type.GetMethod("ShowTheme").Invoke(controller, new object[] { index, Vector2.zero, false });
            void Advance() => type.GetMethod("AdvanceTransition").Invoke(controller, new object[] { 1000f });

            var existing = NewMob(Vector3.zero);
            yield return null;
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.None));

            Show(0);
            yield return null;
            Assert.That(Transitioning(), Is.True, "맵이 퍼지는 중");
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.None), "퍼지는 연출 중에는 외형을 유지한다");
            var duringSpread = NewMob(new Vector3(1f, 0f));
            Assert.That(Applied(duringSpread), Is.EqualTo(MapEffectMap.None), "퍼지는 중에 생긴 잡몹도 아직 숲 외형");

            Advance();
            yield return null;
            Assert.That(Transitioning(), Is.False, "연출이 끝났다");
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.Lava), "철쇄 집행관 맵 = 용암, 끝나는 순간 이미 있는 잡몹까지 바뀐다");
            Assert.That(Applied(duringSpread), Is.EqualTo(MapEffectMap.Lava));

            Show(1);
            yield return null;
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.Lava), "다음 맵이 퍼지는 중에는 이전 외형 유지");
            Advance();
            yield return null;
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.Platform), "영혼 감찰관 맵 = 발판");

            Show(-1);
            Advance();
            yield return null;
            // Main이 시작 전 상태라 timeScale이 0이다. 게임 시간을 기다리면 끝나지 않으므로 Animator를 직접 한 번 갱신해 그림을 확인한다.
            AnimatorOf(existing).Update(0f);
            Assert.That(Applied(existing), Is.EqualTo(MapEffectMap.None), "보스 맵이 끝나 숲으로 돌아오면 외형도 원복");
            Assert.That(AnimatorOf(existing).runtimeAnimatorController.name, Is.EqualTo("MobShadowA"), "잔존 외형 없음");
            Assert.That(SheetOf(existing), Is.EqualTo("mob_shadow_a_walk_8dir"), "잔존 외형 없음");
        }
    }
}
#endif
