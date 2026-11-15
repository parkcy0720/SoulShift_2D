using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossFenceLayoutTests
    {
        private static readonly Rect Area = new Rect(5f, 5f, 70f, 46f);

        [Test]
        public void ChainFenceKind_UsesExplicitNumber203()
        {
            Assert.That((int)BossPatternKind.ChainFence, Is.EqualTo(203));
        }

        [Test]
        public void ClampSegmentCount_KeepsWithinLimits()
        {
            Assert.That(BossFenceLayout.ClampSegmentCount(1), Is.EqualTo(BossFenceLayout.MinSegments));
            Assert.That(BossFenceLayout.ClampSegmentCount(16), Is.EqualTo(16));
            Assert.That(BossFenceLayout.ClampSegmentCount(500), Is.EqualTo(BossFenceLayout.MaxSegments));
        }

        [Test]
        public void Build_PlacesSegmentsOnRing_WithTangentRotation()
        {
            var list = new List<BossFenceSegment>();
            var center = new Vector2(40f, 28f);
            int made = BossFenceLayout.Build(center, 3.5f, 0.5f, 16, true, Area, list);

            Assert.That(made, Is.EqualTo(16));
            Assert.That(list.Count, Is.EqualTo(16));
            foreach (var segment in list)
            {
                Assert.That(Vector2.Distance(segment.Center, center), Is.EqualTo(3.5f).Within(0.001f));
            }

            // 첫 조각은 +X 쪽, 접선 = +Y 방향(회전 90도).
            Assert.That(list[0].Center.x, Is.EqualTo(center.x + 3.5f).Within(0.001f));
            Assert.That(list[0].RotationDegrees, Is.EqualTo(90f).Within(0.001f));
        }

        [Test]
        public void SegmentLength_IsLongerThanChord_SoNeighborsOverlap()
        {
            float chord = 2f * 3.5f * Mathf.Sin(Mathf.PI / 16f);
            Assert.That(BossFenceLayout.SegmentLength(3.5f, 16), Is.GreaterThan(chord));
        }

        [Test]
        public void Build_DropsSegmentsOutsidePlayableArea()
        {
            var list = new List<BossFenceSegment>();
            // 왼쪽 벽(x=5)에 중심이 닿은 링: 왼쪽 반이 맵 밖.
            int made = BossFenceLayout.Build(new Vector2(5f, 28f), 3.5f, 0.5f, 16, true, Area, list);

            Assert.That(made, Is.LessThan(16));
            Assert.That(made, Is.GreaterThan(0));
            foreach (var segment in list)
            {
                Assert.That(Area.Contains(segment.Center), Is.True);
            }
        }

        [Test]
        public void Build_WithoutArea_KeepsAllSegments()
        {
            var list = new List<BossFenceSegment>();
            Assert.That(BossFenceLayout.Build(new Vector2(-100f, -100f), 3f, 0.5f, 12, false, default, list), Is.EqualTo(12));
        }

        [Test]
        public void Build_InvalidSize_MakesNothing()
        {
            var list = new List<BossFenceSegment> { new BossFenceSegment(Vector2.zero, 0f, 1f) };
            Assert.That(BossFenceLayout.Build(Vector2.zero, 0f, 0.5f, 16, false, default, list), Is.Zero);
            Assert.That(list, Is.Empty, "이전 내용은 지운다");
            Assert.That(BossFenceLayout.Build(Vector2.zero, 3f, 0f, 16, false, default, list), Is.Zero);
        }

        [Test]
        public void ResolveCenter_InsideMap_KeepsPlayerPosition()
        {
            var player = new Vector2(40f, 28f);
            Assert.That(BossFenceLayout.ResolveCenter(player, 3.5f, 0.5f, true, Area, 0.5f), Is.EqualTo(player));
        }

        [Test]
        public void ResolveCenter_NearWall_PullsCenterInsideMap_AndStillContainsPlayer()
        {
            var player = new Vector2(8f, 28f); // 벽에서 3 떨어짐: 링 반지름 3.5 + 0.25 = 3.75 안쪽으로 당긴다.
            var center = BossFenceLayout.ResolveCenter(player, 3.5f, 0.5f, true, Area, 0.5f);

            Assert.That(center.x, Is.EqualTo(5f + 3.75f).Within(0.001f));
            Assert.That(BossFenceLayout.Contains(center, 3.5f, 0.5f, player, 0.5f), Is.True);
        }

        [Test]
        public void ResolveCenter_PlayerHuggingWall_DoesNotPull_BecauseItWouldLeavePlayerOutside()
        {
            var player = new Vector2(5.6f, 28f);
            var center = BossFenceLayout.ResolveCenter(player, 3.5f, 0.5f, true, Area, 0.5f);

            Assert.That(center, Is.EqualTo(player), "당기면 플레이어가 링 밖이 되므로 플레이어 위치를 중심으로 둔다");
            Assert.That(BossFenceLayout.Contains(center, 3.5f, 0.5f, player, 0.5f), Is.True);
        }

        [Test]
        public void ResolveCenter_AreaSmallerThanRing_UsesAreaCenterOnThatAxis()
        {
            var narrow = new Rect(0f, 0f, 4f, 40f);
            var center = BossFenceLayout.ResolveCenter(new Vector2(0.5f, 20f), 3.5f, 0.5f, true, narrow, 0.3f);

            // x축은 영역 중앙(2)으로 당겨지지만 플레이어(0.5)가 링 안(1.5 < 3.0-0.3)이라 채택된다.
            Assert.That(center.x, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void ResolveCenter_WithoutArea_ReturnsDesired()
        {
            Assert.That(BossFenceLayout.ResolveCenter(new Vector2(3f, 4f), 3.5f, 0.5f, false, default, 0.5f), Is.EqualTo(new Vector2(3f, 4f)));
        }

        [Test]
        public void Contains_RequiresClearanceFromInnerFace()
        {
            var c = Vector2.zero;
            // 안쪽 면 반지름 = 3.5 - 0.25 = 3.25.
            Assert.That(BossFenceLayout.Contains(c, 3.5f, 0.5f, Vector2.zero, 0.5f), Is.True);
            Assert.That(BossFenceLayout.Contains(c, 3.5f, 0.5f, new Vector2(2.7f, 0f), 0.5f), Is.True);
            Assert.That(BossFenceLayout.Contains(c, 3.5f, 0.5f, new Vector2(2.8f, 0f), 0.5f), Is.False, "충돌체가 울타리에 닿으면 가두지 않는다");
            Assert.That(BossFenceLayout.Contains(c, 3.5f, 0.5f, new Vector2(10f, 0f), 0.5f), Is.False);
        }

        [Test]
        public void Contains_PlayerBiggerThanRing_NeverContains()
        {
            Assert.That(BossFenceLayout.Contains(Vector2.zero, 1f, 0.5f, Vector2.zero, 2f), Is.False);
        }
    }
}
