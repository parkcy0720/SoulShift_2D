#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.EnvironmentAttacks;
using SoulShift.Enemies;
using SoulShift.ShopEffects;
using SoulShift.ShopFreeze;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.ShopSlotWiring.Tests
{
    /// <summary>
    /// 상점 슬롯 연결(#417 #418 #423) 시험. 실제 ShopInventory에서 구매·지급 → TryUseSlot(숫자키와 같은 경로) → 실행기 동작을 확인한다.
    /// 화면은 (-10..10, -5..5), 메테오 난수는 고정(0.5 = 화면 중앙)이다. 시간은 Advance로 결정적으로 진행한다.
    /// </summary>
    public sealed class ShopSlotWiringPlayModeTests
    {
        private readonly List<Object> created = new List<Object>();
        private GameObject cameraObject;
        private GameObject owner;
        private CoinWallet wallet;
        private ShopInventory shop;
        private ShopSlotWiring wiring;
        private ShopMeteorEffect meteor;
        private ShopFreezeEffect freeze;
        private PlayerEnvironmentAttack attack;
        private EnemyDefinition definition;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            DestroyLeftovers(); // 앞 시험·씬 로드가 남긴 인벤토리·연결·실행기가 전역 Find에 잡히지 않게 한다.
            cameraObject = new GameObject("WiringTestCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            owner = NewInventory();

            var executors = new GameObject("WiringExecutors");
            created.Add(executors);
            meteor = executors.AddComponent<ShopMeteorEffect>();
            meteor.SetRandomSource(() => 0.5f);
            freeze = executors.AddComponent<ShopFreezeEffect>();
            attack = executors.AddComponent<PlayerEnvironmentAttack>();
            attack.SetRandomSource(() => 0.5f);

            wiring = new GameObject("Wiring").AddComponent<ShopSlotWiring>();
            created.Add(wiring.gameObject);
            wiring.Bind(shop, meteor, freeze, attack);

            definition = CreateDefinition(100000f);
            created.Add(definition);
        }

        private static void DestroyLeftovers()
        {
            foreach (var wiringLeft in Object.FindObjectsByType<ShopSlotWiring>(FindObjectsSortMode.None)) Object.DestroyImmediate(wiringLeft.gameObject);
            foreach (var inventoryLeft in Object.FindObjectsByType<ShopInventory>(FindObjectsSortMode.None)) Object.DestroyImmediate(inventoryLeft.gameObject);
            foreach (var meteorLeft in Object.FindObjectsByType<ShopMeteorEffect>(FindObjectsSortMode.None)) Object.DestroyImmediate(meteorLeft);
            foreach (var freezeLeft in Object.FindObjectsByType<ShopFreezeEffect>(FindObjectsSortMode.None)) Object.DestroyImmediate(freezeLeft);
            foreach (var attackLeft in Object.FindObjectsByType<PlayerEnvironmentAttack>(FindObjectsSortMode.None)) Object.DestroyImmediate(attackLeft);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (meteor != null) meteor.CancelAll();
            if (attack != null) attack.CancelAll();
            foreach (var instance in created)
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }

            created.Clear();
            foreach (var leftover in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (leftover == null) continue;
                var name = leftover.name;
                if (name.StartsWith("ShopEffectFlash") || name.StartsWith("ShopMeteorBody") || name == PlayerEnvironmentAttack.TelegraphName
                    || name == ShopSlotWiring.InstalledName)
                {
                    Object.DestroyImmediate(leftover.gameObject);
                }
            }
        }

        private GameObject NewInventory()
        {
            var go = new GameObject("WiringInventory");
            created.Add(go);
            wallet = go.AddComponent<CoinWallet>();
            shop = go.AddComponent<ShopInventory>();
            shop.Bind(wallet);
            wallet.TryAdd(100000);
            return go;
        }

        private static EnemyDefinition CreateDefinition(float maxHealth)
        {
            var value = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(value);
            serialized.FindProperty("id").stringValue = "enemy.shopwiring.test";
            serialized.FindProperty("displayName").stringValue = "Shop Wiring Test";
            serialized.FindProperty("maxHealth").floatValue = maxHealth;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return value;
        }

        private EnemyHealth SpawnTarget(Vector2 position)
        {
            var go = new GameObject("WiringTarget");
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().radius = 0.25f;
            var health = go.AddComponent<EnemyHealth>();
            go.AddComponent<EnemyStatusEffects>();
            Assert.That(health.Initialize(definition), Is.True);
            return health;
        }

        private void RunMeteorToEnd()
        {
            for (var t = 0f; t < 3f; t += 0.01f) meteor.Advance(0.01f);
        }

        private int SlotOf(string id)
        {
            for (var i = 0; i < ShopInventory.SlotCount; i++)
            {
                if (shop.GetSlot(i).ProductId == id) return i;
            }

            return -1;
        }

        private static int FlashCount() =>
            Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None).Count(r => r.name.StartsWith("ShopEffectFlash") || r.name.StartsWith("ShopMeteorBody"));

        // ── 메테오 ──

        [Test]
        public void Meteor_Purchase_Use_Explodes_ConsumesOne_ClearsSlotAtZero()
        {
            var target = SpawnTarget(Vector2.zero);
            var hits = 0;
            meteor.Exploded += (_, __) => hits++;
            Assert.That(shop.TryPurchase(ShopProductIds.Meteor), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(shop.TryPurchase(ShopProductIds.Meteor), Is.EqualTo(ShopPurchaseResult.Success));
            var slot = SlotOf(ShopProductIds.Meteor);
            Assert.That(slot, Is.GreaterThanOrEqualTo(0));

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            RunMeteorToEnd();

            Assert.That(shop.CountOf(ShopProductIds.Meteor), Is.EqualTo(1), "사용 1회 = 수량 1 감소");
            Assert.That(hits, Is.EqualTo(meteor.MeteorCount), "폭발 발생");
            Assert.That(target.CurrentHealth, Is.EqualTo(100000f - 40f * meteor.MeteorCount).Within(0.01f), "피해는 상품 데이터(Amount 40)");

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.GetSlot(slot).IsEmpty, Is.True, "수량 0이면 슬롯이 비워진다");
            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.EmptySlot));
        }

        [Test]
        public void Meteor_UseWhenExecutorCannotCast_KeepsCount()
        {
            shop.TryPurchase(ShopProductIds.Meteor);
            var slot = SlotOf(ShopProductIds.Meteor);
            Object.DestroyImmediate(cameraObject); // 카메라 화면 범위를 읽을 수 없으면 Cast가 false

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.CountOf(ShopProductIds.Meteor), Is.EqualTo(1), "불가하면 수량 유지");
            Assert.That(meteor.ActiveRunCount, Is.EqualTo(0));
        }

        [Test]
        public void Meteor_ProductValueChange_IsPushedOnEveryUse()
        {
            shop.TryPurchase(ShopProductIds.Meteor);
            shop.TryPurchase(ShopProductIds.Meteor);
            meteor.Configure(8, 0.12f, 2f, 5f); // 실행기 자체 값을 어긋나게 만들어도 상품 값이 이긴다
            var slot = SlotOf(ShopProductIds.Meteor);

            shop.TryUseSlot(slot);

            Assert.That(meteor.Damage, Is.EqualTo(40f));
            Assert.That(meteor.SpawnInterval, Is.EqualTo(0.12f), "상품에 없는 값은 실행기 값 유지");
            Assert.That(meteor.BlastRadius, Is.EqualTo(2f));
        }

        [Test]
        public void Meteor_AllowedInSoulState_NoPlayerObjectIsRead()
        {
            // 연결과 실행기는 플레이어(육체/영혼) 상태를 읽지 않는다. Player 태그 오브젝트가 없어도 사용된다.
            shop.TryPurchase(ShopProductIds.Meteor);
            Assert.That(GameObject.FindWithTag("Player"), Is.Null);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Meteor)), Is.EqualTo(ShopUseResult.Used));
        }

        // ── 얼리기 ──

        [Test]
        public void Freeze_Purchase_Use_FreezesOnScreenTargets_ConsumesOne()
        {
            var inside = SpawnTarget(new Vector2(2f, 1f));
            var outside = SpawnTarget(new Vector2(40f, 0f));
            shop.TryPurchase(ShopProductIds.Freeze);
            var slot = SlotOf(ShopProductIds.Freeze);

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));

            var insideStatus = inside.GetComponent<EnemyStatusEffects>();
            Assert.That(insideStatus.IsFrozen, Is.True);
            Assert.That(insideStatus.FreezeRemaining, Is.EqualTo(5f).Within(0.2f), "얼림 시간은 상품 DurationSeconds");
            Assert.That(outside.GetComponent<EnemyStatusEffects>().IsFrozen, Is.False, "화면 밖은 그대로");
            Assert.That(shop.GetSlot(slot).IsEmpty, Is.True, "수량 1 → 0으로 슬롯 비움");
        }

        [Test]
        public void Freeze_UseWhenExecutorCannotCast_KeepsCount()
        {
            shop.TryPurchase(ShopProductIds.Freeze);
            shop.TryPurchase(ShopProductIds.Freeze);
            Object.DestroyImmediate(cameraObject);

            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.CountOf(ShopProductIds.Freeze), Is.EqualTo(2));
        }

        [Test]
        public void Freeze_AllowedInSoulState_NoPlayerObjectIsRead()
        {
            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(GameObject.FindWithTag("Player"), Is.Null);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used));
        }

        // ── 환경 공격 (구매가 아닌 지급) ──

        [Test]
        public void Environment_Grant_Use_ConsumesOne_RejectedWithoutTargetKeepsCount()
        {
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.BrazierFlame), Is.EqualTo(EnvironmentGrantResult.Granted));
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.BrazierFlame), Is.EqualTo(EnvironmentGrantResult.Granted));
            var id = ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.BrazierFlame);
            var slot = SlotOf(id);
            Assert.That(shop.CountOf(id), Is.EqualTo(2));
            Assert.That(wallet.Balance, Is.EqualTo(100000), "지급은 코인을 쓰지 않는다");

            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Rejected), "화면 안 적이 없으면 사용 불가");
            Assert.That(shop.CountOf(id), Is.EqualTo(2), "불가하면 수량 유지");
            Assert.That(attack.ActiveCastCount, Is.EqualTo(0));

            SpawnTarget(Vector2.zero);
            Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.CountOf(id), Is.EqualTo(1));
            Assert.That(attack.ActiveCastCount, Is.EqualTo(1));
        }

        [Test]
        public void Environment_AllThreeKinds_ShareTheSlotPool_UseTheirOwnKind()
        {
            SpawnTarget(Vector2.zero);
            foreach (EnvironmentAttackKind kind in Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, kind), Is.EqualTo(EnvironmentGrantResult.Granted), kind.ToString());
            }

            shop.TryPurchase(ShopProductIds.Meteor);
            var kinds = new HashSet<EnvironmentAttackKind>();
            attack.Detonated += (kind, _, __) => kinds.Add(kind);
            foreach (EnvironmentAttackKind kind in Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                var slot = SlotOf(ShopSlotWiringRules.EnvironmentItemId(kind));
                Assert.That(slot, Is.GreaterThanOrEqualTo(0));
                Assert.That(shop.TryUseSlot(slot), Is.EqualTo(ShopUseResult.Used), kind.ToString());
            }

            for (var t = 0f; t < 5f; t += 0.05f) attack.Advance(0.05f);
            Assert.That(kinds.Count, Is.EqualTo(3), "세 종류 모두 자기 종류로 폭발");
            Assert.That(SlotOf(ShopProductIds.Meteor), Is.GreaterThanOrEqualTo(0), "상점 상품과 같은 슬롯 풀을 공유");
        }

        [Test]
        public void Environment_GrantRefused_WhenKindIsFull_ReportsKindFull()
        {
            for (var i = 0; i < EnvironmentAttackRules.MaxHoldPerKind; i++)
            {
                Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.Granted));
            }

            var id = ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.WatcherBeam);
            Assert.That(ShopSlotWiring.CanGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.KindFull));
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.KindFull), "종류당 최대 5");
            Assert.That(shop.CountOf(id), Is.EqualTo(5));
        }

        [Test]
        public void Environment_NewKindWhenAllSlotsTaken_ReportsSlotsFull()
        {
            for (var i = 0; i < ShopInventory.SlotCount; i++) Assert.That(shop.TryGrant("filler." + i), Is.True);

            var soulRift = ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.SoulRift);
            Assert.That(ShopSlotWiring.CanGrantEnvironmentAttack(shop, EnvironmentAttackKind.SoulRift), Is.EqualTo(EnvironmentGrantResult.SlotsFull));
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.SoulRift), Is.EqualTo(EnvironmentGrantResult.SlotsFull), "슬롯 가득 → 지급 거부(종류 가득 아님)");
            Assert.That(shop.CountOf(soulRift), Is.EqualTo(0));
        }

        [Test]
        public void Environment_OwnedKindBelowMax_IsGranted_EvenWhenAllSlotsAreTaken()
        {
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.Granted));
            for (var i = 0; i < ShopInventory.SlotCount - 1; i++) Assert.That(shop.TryGrant("filler." + i), Is.True);

            var id = ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.WatcherBeam);
            Assert.That(ShopSlotWiring.CanGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.Granted));
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.WatcherBeam), Is.EqualTo(EnvironmentGrantResult.Granted), "6칸 가득이어도 가진 종류는 수량 여유가 있으면 지급");
            Assert.That(shop.CountOf(id), Is.EqualTo(2));
        }

        [Test]
        public void Environment_CanGrant_DoesNotChangeState()
        {
            ShopSlotWiring.CanGrantEnvironmentAttack(shop, EnvironmentAttackKind.BrazierFlame);
            Assert.That(shop.CountOf(ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.BrazierFlame)), Is.EqualTo(0));
        }

        [Test]
        public void Environment_NullInventoryOrInvalidKind_IsInvalid()
        {
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(null, EnvironmentAttackKind.SoulRift), Is.EqualTo(EnvironmentGrantResult.Invalid));
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, (EnvironmentAttackKind)9), Is.EqualTo(EnvironmentGrantResult.Invalid));
            Assert.That(ShopSlotWiring.CanGrantEnvironmentAttack(shop, (EnvironmentAttackKind)9), Is.EqualTo(EnvironmentGrantResult.Invalid));
        }

        // ── 등록 정책 ──

        [Test]
        public void Registration_Repeated_DoesNotThrow_AndStillWorks()
        {
            Assert.DoesNotThrow(() =>
            {
                wiring.RegisterAll();
                wiring.RegisterAll();
                wiring.Bind(shop, meteor, freeze, attack);
            });

            shop.TryPurchase(ShopProductIds.Meteor);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Meteor)), Is.EqualTo(ShopUseResult.Used));
        }

        [Test]
        public void Registration_TwoWirings_OnlyTheFirstOwnsTheInventory()
        {
            var second = new GameObject("Wiring2");
            created.Add(second);
            var otherMeteor = second.AddComponent<ShopMeteorEffect>();
            otherMeteor.SetRandomSource(() => 0.5f);
            var secondWiring = second.AddComponent<ShopSlotWiring>();
            secondWiring.Bind(shop, otherMeteor, freeze, attack);
            Assert.That(secondWiring.RegisteredInventory == null, Is.True, "두 번째 연결은 등록하지 않는다");
            Assert.That(ShopSlotWiring.PrimaryFor(shop), Is.SameAs(wiring));

            shop.TryPurchase(ShopProductIds.Meteor);
            shop.TryUseSlot(SlotOf(ShopProductIds.Meteor));

            Assert.That(meteor.ActiveRunCount, Is.EqualTo(1), "첫 연결이 실행");
            Assert.That(otherMeteor.ActiveRunCount, Is.EqualTo(0));
        }

        [Test]
        public void Unregister_OfNonOwnerWiring_KeepsTheOwnersEffects()
        {
            var second = new GameObject("Wiring2");
            created.Add(second);
            var secondWiring = second.AddComponent<ShopSlotWiring>();
            secondWiring.Bind(shop, null, freeze, null);

            second.SetActive(false); // 대기 중인 두 번째를 꺼도 첫 연결 등록은 그대로

            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used));
            Assert.That(ShopSlotWiring.PrimaryFor(shop), Is.SameAs(wiring));
        }

        [Test]
        public void Unregister_OfOnlyWiring_RemovesTheEffects()
        {
            shop.TryPurchase(ShopProductIds.Freeze);
            wiring.gameObject.SetActive(false);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.NoEffect), "맡은 연결이 꺼지고 대기자가 없으면 등록 해제");
            Assert.That(ShopSlotWiring.PrimaryFor(shop) == null, Is.True);
        }

        [UnityTest]
        public IEnumerator Unregister_OfOwner_WaitingWiringTakesOver_EvenWhenTheLaterOneIsDisabledFirst()
        {
            var second = new GameObject("Wiring2");
            created.Add(second);
            var secondWiring = second.AddComponent<ShopSlotWiring>();
            secondWiring.Bind(shop, meteor, freeze, attack); // 대기
            shop.TryPurchase(ShopProductIds.Freeze);

            // 나중에 만든 쪽을 끄는 순서: 첫 연결 효과는 그대로 살아 있다(예전에는 NoEffect).
            second.SetActive(false);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used), "나중 연결을 꺼도 효과 유지");

            // 첫 연결을 끄면 다시 켠 대기자가 0.5초 안에 이어받는다.
            second.SetActive(true);
            wiring.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(ShopSlotWiring.PrimaryFor(shop), Is.SameAs(secondWiring), "대기 연결이 이어받음");
            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used));
        }

        [UnityTest]
        public IEnumerator Registry_DropsDestroyedInventoryKeys()
        {
            var before = ShopSlotWiring.PrimaryCount;
            Assert.That(before, Is.GreaterThanOrEqualTo(1));
            Object.DestroyImmediate(owner);
            yield return null;
            wiring.gameObject.SetActive(false); // Unregister/RegisterAll 경로가 파괴된 키를 정리한다
            wiring.gameObject.SetActive(true);
            yield return null;

            Assert.That(ShopSlotWiring.PrimaryCount, Is.EqualTo(0), "파괴된 인벤토리 키는 정적 등록부에 남지 않는다");
            Assert.That(ShopSlotWiring.PrimaryFor(shop) == null, Is.True);
        }

        [Test]
        public void Registration_SurvivesNewRunReset_AndExecutorIsFoundLazily()
        {
            shop.TryPurchase(ShopProductIds.Freeze);
            shop.ResetForNewRun();
            Assert.That(shop.CountOf(ShopProductIds.Freeze), Is.EqualTo(0));

            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used), "새 판 뒤에도 등록 유지");
        }

        [Test]
        public void Wiring_WithoutSceneExecutors_CreatesThemOnUse()
        {
            // 씬에 실행기가 하나도 없어도(Main 현재 상태) 연결 오브젝트가 사용 시점에 만들어 쓴다.
            Object.DestroyImmediate(meteor.gameObject);
            var go = new GameObject("BareWiring");
            Object.DestroyImmediate(wiring.gameObject); // 인벤토리당 연결 하나: 맨 연결이 주인이 되도록 기본 연결을 치운다
            created.Add(go);
            var bare = go.AddComponent<ShopSlotWiring>();
            bare.Bind(shop);

            shop.TryPurchase(ShopProductIds.Meteor);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Meteor)), Is.EqualTo(ShopUseResult.Used));
            Assert.That(go.GetComponent<ShopMeteorEffect>(), Is.Not.Null);
            Assert.That(go.GetComponent<ShopMeteorEffect>().ActiveRunCount, Is.EqualTo(1));
        }

        [Test]
        public void Wiring_CreatedExecutors_ReceiveProductSpecValues()
        {
            Object.DestroyImmediate(meteor.gameObject);
            var go = new GameObject("BareWiringSpec");
            Object.DestroyImmediate(wiring.gameObject); // 인벤토리당 연결 하나: 맨 연결이 주인이 되도록 기본 연결을 치운다
            created.Add(go);
            go.AddComponent<ShopSlotWiring>().Bind(shop);

            shop.TryPurchase(ShopProductIds.Meteor);
            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Meteor)), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used));

            var meteorProduct = shop.FindProduct(ShopProductIds.Meteor);
            var freezeProduct = shop.FindProduct(ShopProductIds.Freeze);
            var createdMeteor = go.GetComponent<ShopMeteorEffect>();
            Assert.That(createdMeteor, Is.Not.Null);
            Assert.That(createdMeteor.Damage, Is.EqualTo(meteorProduct.Amount).Within(0.001f), "만들어진 메테오 실행기가 상품 피해를 받음");
            Assert.That(createdMeteor.Damage, Is.GreaterThan(0f));
            Assert.That(go.GetComponent<ShopFreezeEffect>(), Is.Not.Null);
            Assert.That(freezeProduct.DurationSeconds, Is.GreaterThan(0f));
            Assert.That(go.GetComponent<ShopFreezeEffect>().FreezeSeconds, Is.EqualTo(freezeProduct.DurationSeconds).Within(0.001f), "만들어진 얼리기 실행기가 상품 시간을 받음");
        }

        [Test]
        public void Wiring_WithCreationOff_AndNoExecutor_RejectsAndKeepsCount()
        {
            Object.DestroyImmediate(freeze);
            var serialized = new SerializedObject(wiring);
            serialized.FindProperty("createMissingExecutors").boolValue = false;
            serialized.FindProperty("freeze").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.CountOf(ShopProductIds.Freeze), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Registration_InventoryRecreated_IsRegisteredAgain()
        {
            Object.DestroyImmediate(owner);
            yield return null;
            Assert.That(wiring.RegisteredInventory == null, Is.True, "파괴된 인벤토리는 더 이상 등록 대상이 아니다");

            owner = NewInventory(); // 상품 인벤토리 재생성
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(wiring.RegisteredInventory, Is.SameAs(shop));
            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.EqualTo(ShopUseResult.Used), "재생성된 인벤토리에도 등록됨");
        }

        [Test]
        public void EnsureInstalled_CreatesWiringOnlyWhenInventoryExists_AndOnlyOnce()
        {
            Object.DestroyImmediate(wiring.gameObject);
            var installed = ShopSlotWiring.EnsureInstalled();
            Assert.That(installed, Is.Not.Null);
            created.Add(installed.gameObject);
            Assert.That(ShopSlotWiring.EnsureInstalled(), Is.SameAs(installed), "중복 생성 없음");
            Assert.That(installed.RegisteredInventory, Is.SameAs(shop), "의도한 인벤토리에 등록됨");

            shop.TryPurchase(ShopProductIds.Freeze);
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Freeze)), Is.Not.EqualTo(ShopUseResult.NoEffect), "자동 설치된 연결이 등록함");
        }

        // ── 새 런 정리 ──

        [UnityTest]
        public IEnumerator NewRun_ClearsMeteorAndEnvironmentEffects_ThroughOfficialBindings()
        {
            Object.DestroyImmediate(meteor.gameObject); // 공식 설치 경로(연결이 만든 실행기)로 확인
            var type = Type.GetType("SoulShift.Core.GameFlow, Assembly-CSharp", true);
            var flowObject = new GameObject("WiringFlow");
            created.Add(flowObject);
            var flow = flowObject.AddComponent(type);
            Assert.That((bool)type.GetMethod("StartGame").Invoke(flow, null), Is.True);

            var go = new GameObject("BareWiring2");
            Object.DestroyImmediate(wiring.gameObject); // 인벤토리당 연결 하나: 맨 연결이 주인이 되도록 기본 연결을 치운다
            created.Add(go);
            var bare = go.AddComponent<ShopSlotWiring>();
            bare.Bind(shop);
            yield return null;

            SpawnTarget(Vector2.zero);
            shop.TryPurchase(ShopProductIds.Meteor);
            Assert.That(ShopSlotWiring.TryGrantEnvironmentAttack(shop, EnvironmentAttackKind.BrazierFlame), Is.EqualTo(EnvironmentGrantResult.Granted));
            Assert.That(shop.TryUseSlot(SlotOf(ShopProductIds.Meteor)), Is.EqualTo(ShopUseResult.Used));
            Assert.That(shop.TryUseSlot(SlotOf(ShopSlotWiringRules.EnvironmentItemId(EnvironmentAttackKind.BrazierFlame))), Is.EqualTo(ShopUseResult.Used));
            var createdMeteor = go.GetComponent<ShopMeteorEffect>();
            var createdAttack = go.GetComponent<PlayerEnvironmentAttack>();
            Assert.That(createdMeteor.ActiveRunCount, Is.EqualTo(1));
            Assert.That(createdAttack.ActiveCastCount, Is.EqualTo(1));

            type.GetMethod("GameOver").Invoke(flow, null);
            Assert.That((bool)type.GetMethod("StartGame").Invoke(flow, null), Is.True);
            yield return null;

            Assert.That(createdMeteor.ActiveRunCount, Is.EqualTo(0), "새 런: 진행 중 메테오 정리");
            Assert.That(createdAttack.ActiveCastCount, Is.EqualTo(0), "새 런: 진행 중 환경 공격 예고 정리");
            Assert.That(createdAttack.PendingShapeCount, Is.EqualTo(0));
            Assert.That(FlashCount(), Is.EqualTo(0));
        }
    }
}
#endif
