using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>
    /// 적이 쏘는 직선 투사체. 발사 시점의 방향으로만 날아가며 추적하지 않는다.
    /// 누가 맞는지와 피해 적용은 발사한 쪽(Integration)이 넘기는 판정 함수가 정한다. 판정 함수가 true를 돌려줄 때만 소멸한다.
    /// scaled time으로 움직여 일시정지(timeScale 0) 중에는 멈춘다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyProjectile2D : MonoBehaviour
    {
        private static readonly List<EnemyProjectile2D> Live = new List<EnemyProjectile2D>(8);
        private static readonly List<RaycastHit2D> Hits = new List<RaycastHit2D>(16);

        private Vector2 direction;
        private float speed;
        private float remainingLifetime;
        private float hitRadius;
        private Func<Collider2D, bool> tryHit;
        private Transform owner;
        private EnemyBrain2D ownerBrain;
        private bool hasBounds;
        private Rect bounds;

        public static int LiveCount => Live.Count;
        public Vector2 Direction => direction;
        public float RemainingLifetime => remainingLifetime;

        /// <summary>발사 설정. 방향이 0이거나 속도·수명이 0 이하이거나 판정 함수가 없으면 false(설정하지 않는다).</summary>
        public bool Launch(Vector2 launchDirection, float launchSpeed, float lifetime, float radius,
            Func<Collider2D, bool> hitHandler, Transform launcher = null)
        {
            if (launchDirection.sqrMagnitude < 0.0001f || launchSpeed <= 0f || lifetime <= 0f
                || hitHandler == null)
            {
                return false;
            }

            direction = launchDirection.normalized;
            speed = launchSpeed;
            remainingLifetime = lifetime;
            hitRadius = Mathf.Max(0.01f, radius);
            tryHit = hitHandler;
            owner = launcher;
            ownerBrain = launcher != null ? launcher.GetComponent<EnemyBrain2D>() : null;
            return true;
        }

        /// <summary>이동 가능 범위(월드). 경계에 닿으면 투사체를 제거하고 경계 너머 대상은 맞히지 않는다. 설정하지 않으면 수명으로만 제거한다.</summary>
        public void SetBounds(Rect area)
        {
            hasBounds = true;
            bounds = area;
        }

        /// <summary>살아 있는 적 투사체를 모두 없앤다. 새 런 시작 때 호출한다.</summary>
        public static void DestroyAll()
        {
            for (int i = Live.Count - 1; i >= 0; i--)
            {
                if (Live[i] != null)
                {
                    Destroy(Live[i].gameObject);
                }
            }

            Live.Clear();
        }

        private void OnEnable()
        {
            Live.Add(this);
        }

        private void OnDisable()
        {
            Live.Remove(this);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f)
            {
                return;
            }

            Step(Time.deltaTime * (ownerBrain != null ? ownerBrain.ActionTimeScale : 1f));
        }

        /// <summary>deltaTime만큼 진행한다. 이번 구간 안에서 처음 유효하게 맞은 대상에서 소멸한다.</summary>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f || tryHit == null)
            {
                return;
            }

            // 수명이 끝나거나 경계에 닿는 지점 너머는 검사하지 않는다.
            var from = (Vector2)transform.position;
            float frameTravel = speed * deltaTime;
            float boundaryTravel = DistanceToBoundary(from);
            float travel = Mathf.Min(frameTravel, Mathf.Min(remainingLifetime * speed, boundaryTravel));
            if (travel > 0f && TryHitAlong(from, travel))
            {
                Destroy(gameObject);
                return;
            }

            remainingLifetime -= deltaTime;
            if (remainingLifetime <= 0f || boundaryTravel <= frameTravel)
            {
                Destroy(gameObject);
                return;
            }

            transform.position = from + direction * travel;
        }

        /// <summary>진행 방향으로 경계까지 남은 거리. 경계 정보가 없으면 제한이 없고, 이미 밖이면 0이다.</summary>
        private float DistanceToBoundary(Vector2 from)
        {
            if (!hasBounds)
            {
                return float.MaxValue;
            }

            if (from.x < bounds.xMin || from.x > bounds.xMax || from.y < bounds.yMin || from.y > bounds.yMax)
            {
                return 0f;
            }

            return Mathf.Min(AxisDistance(from.x, direction.x, bounds.xMin, bounds.xMax),
                AxisDistance(from.y, direction.y, bounds.yMin, bounds.yMax));
        }

        private static float AxisDistance(float position, float axisDirection, float min, float max)
        {
            if (axisDirection > 0f)
            {
                return (max - position) / axisDirection;
            }

            return axisDirection < 0f ? (min - position) / axisDirection : float.MaxValue;
        }

        private bool TryHitAlong(Vector2 from, float distance)
        {
            var filter = new ContactFilter2D { useTriggers = true };
            Physics2D.CircleCast(from, hitRadius, direction, filter, Hits, distance);
            Hits.Sort((a, b) => a.distance.CompareTo(b.distance));
            bool consumed = false;
            for (int i = 0; i < Hits.Count && !consumed; i++)
            {
                var collider = Hits[i].collider;
                if (collider == null || (owner != null && collider.transform.IsChildOf(owner)))
                {
                    continue;
                }

                consumed = tryHit(collider);
            }

            Hits.Clear();
            return consumed;
        }
    }
}
