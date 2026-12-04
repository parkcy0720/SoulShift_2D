using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class WaveSirenEditorTests
    {
        private const string Path = "Assets/_Project/Audio/Resources/SoulSfx/wave.siren.wav";
        [Serializable] private sealed class Manifest { public Row[] rows; }
        [Serializable] private sealed class Row { public string id, source, path, sha256; public float seconds; }

        [Test]
        public void Id_ResolvesToThreeSecondMono44100Clip_AndPcm16File()
        {
            var ids = Type.GetType("SoulShift.Player.SoulSfxExtraIds, Assembly-CSharp", true);
            Assert.That(ids.GetField("WaveSiren").GetRawConstantValue(), Is.EqualTo("wave.siren"));
            var clip = Resources.Load<AudioClip>("SoulSfx/wave.siren");
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.channels, Is.EqualTo(1));
            Assert.That(clip.frequency, Is.EqualTo(44100));
            Assert.That(clip.samples, Is.EqualTo(132300));
            Assert.That(clip.length, Is.EqualTo(3f).Within(.0001f));
            var importer = (AudioImporter)AssetImporter.GetAtPath(Path);
            Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM));
            using (var reader = new BinaryReader(File.OpenRead(Path)))
            {
                Assert.That(new string(reader.ReadChars(4)), Is.EqualTo("RIFF"));
                reader.ReadInt32();
                Assert.That(new string(reader.ReadChars(4)), Is.EqualTo("WAVE"));
                while (reader.BaseStream.Position < reader.BaseStream.Length)
                {
                    var chunk = new string(reader.ReadChars(4)); var size = reader.ReadInt32();
                    if (chunk == "fmt ")
                    {
                        Assert.That(reader.ReadInt16(), Is.EqualTo(1), "PCM");
                        Assert.That(reader.ReadInt16(), Is.EqualTo(1), "mono");
                        Assert.That(reader.ReadInt32(), Is.EqualTo(44100));
                        reader.ReadInt32(); reader.ReadInt16();
                        Assert.That(reader.ReadInt16(), Is.EqualTo(16));
                        return;
                    }
                    reader.BaseStream.Seek(size + size % 2, SeekOrigin.Current);
                }
                Assert.Fail("fmt chunk missing");
            }
        }

        [Test]
        public void Manifest_RecordsTheSelectedCreatorLicenseDurationAndMatchingHash()
        {
            var json = File.ReadAllText("Assets/_Project/Audio/sfx_manifest.json");
            var rows = JsonUtility.FromJson<Manifest>("{\"rows\":" + json + "}").rows;
            Assert.That(rows.Count(item => item.id == "wave.siren"), Is.EqualTo(1));
            var row = rows.Single(item => item.id == "wave.siren");
            Assert.That(row.source, Does.Contain("8footdino_on_scratch").And.Contain("Pixabay Content License").And.Contain("301729"));
            Assert.That(row.path, Is.EqualTo(Path));
            Assert.That(row.seconds, Is.EqualTo(3));
            using (var hash = SHA256.Create())
                Assert.That(BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(Path))).Replace("-", "").ToLowerInvariant(), Is.EqualTo(row.sha256));
            Assert.That(File.ReadAllText("Assets/_Project/Audio/README_SFX.md"), Does.Contain(row.sha256));
        }
    }
}
