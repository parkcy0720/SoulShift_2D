using UnityEngine;

namespace SoulShift.Skills
{
    public enum DropKind { Coin, Potion }

    [CreateAssetMenu(fileName = "DropDefinition", menuName = "Soul Shift/Skills/Drop Definition")]
    public sealed class DropDefinition : ScriptableObject
    {
        [SerializeField] private DropKind kind;
        [SerializeField, Min(1), Tooltip("드롭 1개의 코인 지급량 또는 물약 회복 요청량. 팀 합의 후 입력합니다.")]
        private int amount;
        [SerializeField] private Sprite sprite;
        [SerializeField] private RuntimeAnimatorController visualAnimator;

        public DropKind Kind => kind;
        public int Amount => amount;
        public Sprite Sprite => sprite;
        public RuntimeAnimatorController VisualAnimator => visualAnimator;
        public bool IsValid => (kind == DropKind.Coin || kind == DropKind.Potion) && amount > 0;
    }
}
