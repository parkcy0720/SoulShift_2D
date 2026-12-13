using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Player.Tests
{
    public sealed class TimeOverSfxAssetTests
    {
        [TestCase("boss.timeover_jump", 0.9f)]
        [TestCase("boss.timeover_slam", 1.25f)]
        public void Cue_IsMono44100PcmAndMatchesLength(string id, float length)
        {
            var path = "Assets/_Project/Audio/Resources/SoulSfx/" + id + ".wav";
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.channels, Is.EqualTo(1));
            Assert.That(clip.frequency, Is.EqualTo(44100));
            Assert.That(clip.length, Is.EqualTo(length).Within(0.001f));
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM));
        }

        [Test]
        public void Impact_HasBoundedLifetimeAndPool()
        {
            var type = Type.GetType("SoulShift.Player.PlayerTimeOverImpactFx, Assembly-CSharp", true);
            Assert.That(type.GetField("MaxSeconds").GetRawConstantValue(), Is.EqualTo(1f));
            Assert.That(type.GetField("MaxDust").GetRawConstantValue(), Is.EqualTo(12));
            Assert.That(type.GetField("MaxDebris").GetRawConstantValue(), Is.EqualTo(8));
        }
    }
}
