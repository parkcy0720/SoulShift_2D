using System.Collections.Generic;

namespace SoulShift.Player
{
    /// <summary>
    /// 전용 클립이 아직 없는 효과음 ID를 기존 클립에 임시로 연결하는 표(#372, 임시 소리 — 전용 클립이 들어오면 교체·삭제).
    /// 같은 ID의 `Resources/SoulSfx/&lt;id&gt;` 클립이 있으면 그쪽이 우선하므로, 전용 WAV를 추가하면 이 줄은 자동으로 무시된다.
    /// 새 오디오 파일을 반입하지 않고 ID만 먼저 확정하기 위한 장치다. 최종 소리 선택·청취 확인은 사람이 한다.
    /// </summary>
    public static class SoulSfxTemporaryClips
    {
        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            // ── 보스 패턴 예고음 (우선 재생): 패턴마다 다른 클립 ──
            { "boss.warning.chain_charge", "boss.hunter.attack" },
            { "boss.warning.soul_absorb", "skill.mage.mind_control" },
            { "boss.warning.spiral_barrage", "skill.assassin.fan_daggers" },
            { "boss.warning.shadow_clone", "skill.assassin.shadow_dash" },
            { "boss.warning.soul_bomb", "skill.mage.wandering_embers" },
            { "boss.warning.chain_pull", "boss.warden.attack" },
            { "boss.warning.chain_sweep", "skill.knight.battle_roar" },
            { "boss.warning.ground_slam", "skill.golem.earth_pulse" },
            { "boss.warning.chain_fence", "skill.golem.thorn_armor" },
            { "boss.warning.chain_march", "skill.golem.boulder_rampage" },
            { "boss.warning.tracking_beam", "skill.mage.chain_lightning" },
            { "boss.warning.watcher_eyes", "boss.inspector.attack" },
            { "boss.warning.teleport", "skill.assassin.shadow_pursuit" },
            { "boss.warning.homing_barrage", "skill.mage.wandering_embers" },
            { "boss.warning.prism_cross", "skill.mage.chain_lightning" },
            // ── 보스 패턴 실행음 ──
            // 돌진·탄막·충격 계열 3개는 기본 패턴과 같은 클립을 의도적으로 공유한다(ID는 따로).
            { "boss.chain_charge", "boss.charge" },
            { "boss.soul_absorb", "skill.mage.mind_control.impact" },
            { "boss.spiral_barrage", "boss.radial" },
            { "boss.shadow_clone", "skill.assassin.shadow_dash.impact" },
            { "boss.soul_bomb", "skill.golem.earth_pulse.impact" },
            { "boss.chain_pull", "skill.golem.boulder_throw" },
            { "boss.chain_sweep", "skill.knight.sword_wave" },
            { "boss.ground_slam", "boss.shockwave" },
            { "boss.chain_fence", "skill.golem.thorn_armor.impact" },
            { "boss.chain_march", "skill.golem.boulder_rampage.impact" },
            { "boss.tracking_beam", "skill.mage.chain_lightning.impact" },
            { "boss.watcher_eyes", "skill.mage.frost_field" },
            { "boss.teleport", "skill.assassin.shadow_pursuit.impact" },
            { "boss.homing_barrage", "skill.mage.wandering_embers.impact" },
            { "boss.prism_cross", "skill.mage.chain_lightning.impact" },
        };

        /// <summary>임시 연결된 효과음 ID와 그 클립 ID의 읽기 전용 목록(시험·점검용).</summary>
        public static IReadOnlyDictionary<string, string> All => Map;

        public static bool TryGetClipId(string id, out string clipId)
        {
            clipId = null;
            return id != null && Map.TryGetValue(id, out clipId);
        }
    }
}
