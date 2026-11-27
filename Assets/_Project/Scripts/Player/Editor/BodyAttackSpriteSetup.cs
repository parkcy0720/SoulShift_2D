using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>육체 공격 시트를 고정 셀로 분할하고 Player Prefab의 BodyAttackEffect에 프레임을 연결한다. 다시 실행해도 안전하다.</summary>
    public static class BodyAttackSpriteSetup
    {
        private const string MotionRoot = "Assets/_Project/Art/Characters/Generated/BasicAttackMotion_v1";
        private const string FxRoot = "Assets/_Project/Art/Characters/Generated/BasicAttack_v1";
        // v2 시트(파일 이름 유지): #622에서 판정 반경 3.5(기사·골렘 모두)에 맞춰 다시 만든 크기. 기사 248px 셀(반지름 112px=3.5), 골렘 256px 셀(반지름 약 110px).
        private const string FxRootV2 = "Assets/_Project/Art/Characters/Generated/BasicAttack_v2";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        // 시트의 행은 위에서 아래로 S,SW,W,NW,N,NE,E,SE. 몸동작은 모두 128px 6열×8행이다.
        private const int MotionCell = 128;
        private const int MotionColumns = 6;

        [MenuItem("Tools/SoulShift/Art/Apply Body Attack Sprites (All)")]
        public static void ApplyAll()
        {
            ApplyKnight();
            ApplyGolem();
            ApplyAssassin();
            ApplyMage();
        }

        [MenuItem("Tools/SoulShift/Art/Apply Knight Attack Sprites")]
        public static void ApplyKnight()
        {
            // 휘두르기 이펙트(v2) 248px 7열×8행, 반지름 약 112px=반경 3.5, 90도 부채꼴 그림. 가장 가까운 적 방향으로 그린다. 테스트 육체(test_knight)도 기사와 같은 연출을 쓴다.
            var fx = Slice(FxRootV2, "knight_slash_8dir", 248, 7, 8);
            Assign(new[] { "knight", "test_knight" }, Pose("knight"), MotionColumns, fx, 7, fxDirectional: true, forwardOffset: 0f);
        }

        [MenuItem("Tools/SoulShift/Art/Apply Golem Attack Sprites")]
        public static void ApplyGolem()
        {
            // 내려치기 이펙트(v2)는 256px 7열×1행이고 방향이 없다. 플레이어 중심 반경 3.5 원으로 퍼진다.
            var fx = Slice(FxRootV2, "golem_slam_fx", 256, 7, 1);
            Assign(new[] { "golem" }, Pose("golem"), MotionColumns, fx, 7, fxDirectional: false, forwardOffset: 0f);
        }

        [MenuItem("Tools/SoulShift/Art/Apply Assassin Attack Sprites")]
        public static void ApplyAssassin()
        {
            // 표창은 공용 발사기가 그리고, 손을 뻗는 순간의 잔상은 몸동작 시트에 들어 있다.
            var pose = Slice(MotionRoot, "assassin_throw_8dir", MotionCell, MotionColumns, 8);
            Assign(new[] { "assassin" }, pose, MotionColumns, new Sprite[0], 7, fxDirectional: true, forwardOffset: 0f);
        }

        [MenuItem("Tools/SoulShift/Art/Apply Mage Attack Sprites")]
        public static void ApplyMage()
        {
            // 투사체·적중 이펙트는 PlayerProjectileLauncher(B·C 담당)가 그리므로 여기서는 몸동작만 연결한다.
            Assign(new[] { "mage" }, Pose("mage"), MotionColumns, new Sprite[0], 7, fxDirectional: true, forwardOffset: 0f);
        }

        private static Sprite[] Pose(string form) =>
            SoulAttackSpriteSetup.SliceSheet($"{MotionRoot}/{form}_attack_8dir.png", $"{form}_attack_8dir", MotionCell, MotionColumns, 8);

        private static Sprite[] Slice(string root, string name, int cell, int columns, int rows) =>
            SoulAttackSpriteSetup.SliceSheet($"{root}/{name}.png", name, cell, columns, rows);

        private static void Assign(string[] bodyIds, Sprite[] pose, int poseColumns, Sprite[] fx, int fxColumns,
            bool fxDirectional, float forwardOffset)
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var effect = root.GetComponent<BodyAttackEffect>();
                if (effect == null) effect = root.AddComponent<BodyAttackEffect>();

                var so = new SerializedObject(effect);
                var visuals = so.FindProperty("visuals");
                foreach (var bodyId in bodyIds)
                {
                    var element = FindOrAdd(visuals, bodyId);
                    SetSprites(element.FindPropertyRelative("poseFrames"), pose);
                    element.FindPropertyRelative("poseColumns").intValue = poseColumns;
                    SetSprites(element.FindPropertyRelative("fxFrames"), fx);
                    element.FindPropertyRelative("fxColumns").intValue = fxColumns;
                    element.FindPropertyRelative("fxDirectional").boolValue = fxDirectional;
                    element.FindPropertyRelative("fxForwardOffset").floatValue = forwardOffset;
                }

                so.ApplyModifiedProperties();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"{string.Join(", ", bodyIds)} 공격 스프라이트 연결 완료: 몸동작 {pose.Length}, 이펙트 {fx.Length}");
        }

        private static SerializedProperty FindOrAdd(SerializedProperty visuals, string bodyId)
        {
            for (int i = 0; i < visuals.arraySize; i++)
            {
                var element = visuals.GetArrayElementAtIndex(i);
                if (element.FindPropertyRelative("bodyId").stringValue == bodyId) return element;
            }

            visuals.arraySize++;
            var added = visuals.GetArrayElementAtIndex(visuals.arraySize - 1);
            added.FindPropertyRelative("bodyId").stringValue = bodyId;
            return added;
        }

        private static void SetSprites(SerializedProperty array, Sprite[] sprites)
        {
            array.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
