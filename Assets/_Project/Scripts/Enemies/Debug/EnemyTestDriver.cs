using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Enemies.Debugging
{
    /// <summary>EnemyCorpseTest Scene에서 버튼으로 피해·시체 전환을 확인한다.</summary>
    public sealed class EnemyTestDriver : MonoBehaviour
    {
        [SerializeField] private EnemyHealth enemy;
        [SerializeField, Min(1f)] private float damagePerHit = 25f;

        public void SetEnemy(EnemyHealth value) => enemy = value;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 320, 220), GUI.skin.box);
            GUILayout.Label("Enemy / Corpse Test");
            if (enemy == null)
            {
                GUILayout.Label("적 참조가 없습니다.");
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label($"HP: {enemy.CurrentHealth:0.0} / {enemy.MaxHealth:0.0}");
            GUILayout.Label($"Alive: {enemy.IsAlive}");
            var corpse = enemy.GetComponent<EnemyCorpse>();
            if (corpse != null)
            {
                GUILayout.Label($"Corpse: {corpse.IsAvailable} ({corpse.RemainingLifetime:0.0}s)");
            }

            if (enemy.IsAlive && GUILayout.Button($"{damagePerHit:0} Damage"))
            {
                enemy.TryTakeDamage(new DamageInfo(damagePerHit, gameObject));
            }

            GUILayout.Label("적은 Target을 추적하고 사거리 안에서 공격 요청을 보냅니다.");
            GUILayout.Label("사망하면 Collider가 Trigger가 되고 10초 뒤 사라집니다.");
            GUILayout.EndArea();
        }
    }
}
