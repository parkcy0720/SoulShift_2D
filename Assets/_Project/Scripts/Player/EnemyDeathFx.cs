using SoulShift.Integration;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 일반 적이 죽는 순간 연기(6프레임)와 파편 4개를 만든다. 보스·플레이어는 제외한다(보스는 BossFeelFx가 폭발을 낸다).
    /// 연출만 하고 HP·시체·게임 시간에는 관여하지 않는다. 에셋이 없으면 아무것도 하지 않는다.
    /// </summary>
    public static class EnemyDeathFx
    {
        private const int DebrisCount = 4;
        private const int MaxKillsPerFrame = 6;

        private static int countedFrame = -1;
        private static int killsThisFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            countedFrame = -1;
            killsThisFrame = 0;
        }

        /// <summary>죽은 대상이 일반 적이면 연출을 재생하고 true. 보스·플레이어·한 프레임 상한 초과·에셋 없음이면 false.</summary>
        public static bool TryPlay(GameObject target, SpriteRenderer source, Vector2 center)
        {
            if (target == null || IsBossOrPlayer(target) || SoulShift.Mobs.MobElite.IsEliteObject(target)) return false;
            if (countedFrame != Time.frameCount) { countedFrame = Time.frameCount; killsThisFrame = 0; }
            if (killsThisFrame >= MaxKillsPerFrame) return false;

            var puff = BossFeelFxSprites.Load(BossFeelFxSprites.EnemyPuff);
            var debris = BossFeelFxSprites.Load(BossFeelFxSprites.EnemyDebris);
            if (puff.Length == 0 && debris.Length == 0) return false;

            killsThisFrame++;
            var scene = target.scene;
            var layer = source != null ? source.sortingLayerID : 0;
            var order = source != null ? source.sortingOrder : 0;

            // 연기는 시체·몸 위에 겹쳐 그린다(스파크 120보다는 아래).
            if (puff.Length > 0)
                BossSpriteFx.Play(puff, BossFeelFxSprites.PuffFps, center, 1f, layer, order + 2, scene);

            if (debris.Length > 0)
                for (var i = 0; i < DebrisCount; i++)
                    DeathDebris.Spawn(debris[i % debris.Length], center, layer, order + 3, scene);
            return true;
        }

        private static bool IsBossOrPlayer(GameObject target) =>
            target.GetComponent<BossEntrance>() != null || target.GetComponent<PlayerStateController>() != null;
    }
}
