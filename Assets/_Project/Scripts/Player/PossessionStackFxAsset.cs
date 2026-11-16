using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의 스택 이펙트(#426) 프레임 데이터. Resources/PossessionStackFx로 불러온다.
    /// Editor 메뉴 'Tools/SoulShift/Player/Build Possession Stack Fx Asset'이 Art/Effects/PossessionShop_v1의 시트에서 채운다.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulShift/Possession Stack Fx", fileName = "PossessionStackFx")]
    public sealed class PossessionStackFxAsset : ScriptableObject
    {
        public const string ResourceName = "PossessionStackFx";

        [Header("레벨업 이펙트 (10·20·30·40·50스택 도달마다)")]
        public Sprite[] levelUpFrames = Array.Empty<Sprite>();

        [Header("뾰로롱 이펙트 (최대 단계 50스택 도달)")]
        public Sprite[] unlockFrames = Array.Empty<Sprite>();

        [Tooltip("초당 프레임. 시트의 .anim은 12fps지만 눈에 잘 띄게 느리게 둔다(임시값, 6프레임이라 9fps면 약 0.67초).")]
        [Min(1f)] public float fps = 9f;

        [Tooltip("이펙트 크기 배율. 1이면 시트 원본 크기로 캐릭터(약 50×60px)와 비슷한 폭이다(임시값).")]
        [Min(0.1f)] public float scale = 1f;

        [Tooltip("플레이어 위치 기준 이펙트 중심(유닛). 몸 중앙에 맞춘다(임시값).")]
        public Vector2 offset = Vector2.zero;
    }
}
