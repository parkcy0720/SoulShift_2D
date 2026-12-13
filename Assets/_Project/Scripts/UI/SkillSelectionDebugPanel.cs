using SoulShift.Skills;
using SoulShift.SkillsIntegration;
using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 테스트 Scene 전용. 시체 없이 육체별 선택 화면을 열고, 10칸 채우기·만렙 만들기로 교체·코인 화면을 확인한다.
    /// 실제 게임에서는 A의 빙의(Possessed)가 C의 세션을 연다. 여기서는 같은 세션 API(TryBegin)를 직접 부른다.
    /// </summary>
    public class SkillSelectionDebugPanel : MonoBehaviour
    {
        [SerializeField] private PlayerSkillSelectionBinding selection;
        [SerializeField] private BodySkillCandidateCatalog catalog;

        [Tooltip("10칸 채우기에 쓰는 스킬. 서로 다른 ID 10개 이상.")]
        [SerializeField] private SkillDefinition[] fillSkills = System.Array.Empty<SkillDefinition>();

        [SerializeField] private string[] bodyIds = { "knight", "mage", "assassin", "golem" };
        [SerializeField] private Rect area = new Rect(10, 10, 200, 360);

        private SkillInventory Inventory => selection != null ? selection.GetComponent<SkillInventory>() : null;

        private void OnGUI()
        {
            if (selection == null || selection.Session == null || catalog == null)
            {
                GUILayout.Label("선택 세션·카탈로그 참조가 없습니다.");
                return;
            }

            var session = selection.Session;
            var inventory = Inventory;
            GUILayout.BeginArea(area);
            GUILayout.Label($"세션 {session.SessionId}: {session.State}");
            GUILayout.Label($"보유 {inventory.Count}/{SkillInventory.Capacity}");

            foreach (var bodyId in bodyIds)
            {
                if (GUILayout.Button($"빙의: {bodyId}")) session.TryBegin(bodyId, catalog);
            }

            GUILayout.Space(6);
            if (GUILayout.Button("10칸 채우기(Lv.1)")) Fill(inventory);
            if (GUILayout.Button($"기사 3종 Lv.{SkillDefinition.MaxLevel}로")) MaxBody(inventory, "knight");
            if (GUILayout.Button("인벤토리 비우기")) inventory.ResetInventory();
            GUILayout.EndArea();
        }

        // 다른 육체 스킬 9개 + 기사 스킬 1개로 채운다. 기사로 빙의하면 레벨업 후보 1개와 교체가 필요한 새 스킬 2개가 나온다.
        private void Fill(SkillInventory inventory)
        {
            inventory.ResetInventory();
            catalog.GetCandidates("knight", out var knight);
            foreach (var skill in fillSkills)
            {
                if (inventory.Count >= SkillInventory.Capacity - 1) break;
                if (skill == null || Contains(knight, skill)) continue;
                inventory.TryStore(skill, 1, out _);
            }

            if (knight.Count > 0) inventory.TryStore(knight[0], 1, out _);
        }

        private void MaxBody(SkillInventory inventory, string bodyId)
        {
            inventory.ResetInventory();
            if (catalog.GetCandidates(bodyId, out var skills) != SkillCandidateLookupResult.Success) return;
            foreach (var skill in skills)
            {
                inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            }
        }

        private static bool Contains(System.Collections.Generic.IReadOnlyList<SkillDefinition> list, SkillDefinition skill)
        {
            foreach (var item in list)
            {
                if (item == skill) return true;
            }

            return false;
        }
    }
}
