using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    /// <summary>
    /// #637 사운드 재점검·추가 음원 시험. Player 코드는 기본 어셈블리라 리플렉션으로 부른다.
    /// 청취(구분·음량 느낌·겹침)는 사람이 해야 하므로 여기서는 파일·ID·수치·연결 규칙만 확인한다.
    /// </summary>
    public sealed class SoulSfxIssue637Tests
    {
        private const string SfxRoot = "Assets/_Project/Audio/Resources/SoulSfx/";
        private const string ManifestPath = "Assets/_Project/Audio/sfx_manifest.json";
        private static readonly Type Ids = Type.GetType("SoulShift.Player.SoulSfxExtraIds, Assembly-CSharp", true);
        private static readonly string[] NewIds = { "shop.open", "shop.hover", "shop.purchase", "map.lava_sizzle", "map.plate_step", "death.slow" };

        [Serializable] private sealed class Manifest { public Row[] rows; }
        [Serializable] private sealed class Row { public string id, family, status, path; public float seconds, rms_dbfs, peak_dbfs, energy_above_4khz; }

        private static Row[] Rows() => JsonUtility.FromJson<Manifest>("{\"rows\":" + File.ReadAllText(ManifestPath) + "}").rows;

        [Test]
        public void CodeIds_MatchTheSixNewClips()
        {
            var fromCode = (string[])Ids.GetField("All").GetValue(null);
            CollectionAssert.AreEquivalent(NewIds, fromCode);
            foreach (var id in fromCode)
                Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(SfxRoot + id + ".wav"), Is.Not.Null, id + " 음원이 없으면 소리가 조용히 사라진다");
        }

        [Test]
        public void NewClips_AreMonoPcm_InManifest_AndWithinTheHouseLimits()
        {
            var rows = Rows().ToDictionary(r => r.id);
            foreach (var id in NewIds)
            {
                Assert.That(rows.ContainsKey(id), Is.True, id + " manifest 행");
                var row = rows[id];
                Assert.That(row.path, Is.EqualTo(SfxRoot + id + ".wav"), id);
                Assert.That(row.peak_dbfs, Is.LessThanOrEqualTo(-7.5f), id + " Peak는 기존 효과음 상한(-7.5dBFS)을 넘지 않는다");
                Assert.That(row.energy_above_4khz, Is.LessThan(.15f), id);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(row.path);
                Assert.That(clip.channels, Is.EqualTo(1), id);
                Assert.That(clip.frequency, Is.EqualTo(44100), id);
                Assert.That(clip.length, Is.EqualTo(row.seconds).Within(.01f), id);
            }
        }

        // 볼륨 균형: 같은 묶음끼리 비교하기 전에, 어떤 음원도 전체에서 크게 튀지 않는지 본다(#614·#615는 BGM·masterVolume만 바꿨다).
        [Test]
        public void EveryClip_StaysInsideTheSharedLoudnessBand()
        {
            var rows = Rows();
            var tooLoud = rows.Where(r => r.rms_dbfs > -17f || r.peak_dbfs > -7.4f).Select(r => r.id + " rms " + r.rms_dbfs + " peak " + r.peak_dbfs).ToArray();
            var tooQuiet = rows.Where(r => r.rms_dbfs < -33f).Select(r => r.id + " rms " + r.rms_dbfs).ToArray();
            Assert.That(tooLoud, Is.Empty, "너무 큰 음원");
            Assert.That(tooQuiet, Is.Empty, "너무 작은 음원");
        }

        [Test]
        public void NewClips_SitNearTheirNeighbours_NotAboveThem()
        {
            var rows = Rows();
            double Median(IEnumerable<float> v) { var a = v.OrderBy(x => x).ToArray(); return a[a.Length / 2]; }
            var ui = Median(rows.Where(r => r.id.StartsWith("ui.") || r.id.StartsWith("item.")).Select(r => r.rms_dbfs));
            foreach (var id in new[] { "shop.open", "shop.hover", "shop.purchase" })
                Assert.That(rows.Single(r => r.id == id).rms_dbfs, Is.InRange(ui - 6f, ui + 1.5f), id + "은 UI·아이템 소리(" + ui + "dBFS) 근처여야 한다");
            var hazard = Median(rows.Where(r => r.id.StartsWith("hazard.") && !r.id.StartsWith("hazard.warning")).Select(r => r.rms_dbfs));
            Assert.That(rows.Single(r => r.id == "map.lava_sizzle").rms_dbfs, Is.InRange(hazard - 4f, hazard + 1.5f));
            Assert.That(rows.Single(r => r.id == "map.plate_step").rms_dbfs, Is.InRange(ui - 3f, ui + 1.5f));
        }

        [Test]
        public void EnvironmentAttack_UsesTheExistingHazardClips_ForEveryKind()
        {
            var method = Ids.GetMethod("EnvironmentAttackDetonation");
            var kindType = Type.GetType("SoulShift.EnvironmentAttacks.EnvironmentAttackKind, SoulShift.EnvironmentAttacks", true);
            var expected = new Dictionary<string, string> { { "BrazierFlame", "hazard.furnace" }, { "WatcherBeam", "hazard.watch_beam" }, { "SoulRift", "hazard.soul_rift" } };
            foreach (var pair in expected)
            {
                var id = (string)method.Invoke(null, new[] { Enum.Parse(kindType, pair.Key) });
                Assert.That(id, Is.EqualTo(pair.Value));
                Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(SfxRoot + id + ".wav"), Is.Not.Null, id);
            }
            Assert.That(method.Invoke(null, new[] { Enum.ToObject(kindType, 99) }), Is.Null, "알 수 없는 종류는 소리 없음");
        }

        [Test]
        public void SlowMotionSound_PlaysOnlyWhenItTurnsOn()
        {
            var method = Ids.GetMethod("SlowMotionStarted");
            bool Started(bool was, bool now) => (bool)method.Invoke(null, new object[] { was, now });
            Assert.That(Started(false, true), Is.True);
            Assert.That(Started(true, true), Is.False, "슬로모션 중에는 다시 내지 않는다");
            Assert.That(Started(true, false), Is.False);
            Assert.That(Started(false, false), Is.False);
        }

        // 기존 소리와 겹쳐 같은 이름으로 두 번 등록되면 어느 쪽이 나는지 알 수 없다.
        [Test]
        public void NoDuplicateIds_AndEveryManifestClipExists()
        {
            var rows = Rows();
            Assert.That(rows.GroupBy(r => r.id).Where(g => g.Count() > 1).Select(g => g.Key), Is.Empty);
            foreach (var row in rows) Assert.That(File.Exists(row.path), Is.True, row.path);
        }
    }
}
