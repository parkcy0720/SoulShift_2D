#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public sealed class StoryGameplayTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject root;
        private Component flow, story;
        private readonly List<Object> temporaryArt = new List<Object>();
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods(Flags)
            .First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string name) => (T)target.GetType().GetProperty(name, Flags).GetValue(target);
        private string State => Get<object>(flow, "State").ToString();

        // 테스트 실행 중에는 스토리 자동 재생이 막혀 있다(StoryTestRunGuard). 이 시험은 스토리를 확인하므로 켠다.
        private static PropertyInfo SuppressStory => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("SuppressStoryForTests");
        private static PropertyInfo StoryEnabledSetting => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("StoryEnabled");
        private bool previousSuppress, previousEnabled;

        [SetUp] public void SetUp()
        {
            previousSuppress = (bool)SuppressStory.GetValue(null);
            SuppressStory.SetValue(null, false);
            // 사용자 설정(설정 화면의 스토리 끄기)이 시험 결과를 바꾸지 않게 켜 두고, 끝나면 원래 값으로 되돌린다.
            previousEnabled = (bool)StoryEnabledSetting.GetValue(null);
            StoryEnabledSetting.SetValue(null, true);
            root = new GameObject("StoryTest");
            flow = root.AddComponent(Find("Core.GameFlow"));
            story = root.AddComponent(Find("UI.Story.StoryGameplayController"));
            Call(story, "Bind", flow);
        }
        [TearDown] public void TearDown() { Object.DestroyImmediate(root); foreach (var item in temporaryArt) Object.DestroyImmediate(item); temporaryArt.Clear(); Time.timeScale = 1; SuppressStory.SetValue(null, previousSuppress); StoryEnabledSetting.SetValue(null, previousEnabled); }

        [Test] public void StoryDisabledInSettings_StartsAndClearsWithoutStory()
        {
            // 리뷰(#521·#519 P2): 설정에서 스토리를 끄면 도입·보스·엔딩 스토리 없이 바로 진행한다.
            var settings = Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true);
            var enabled = settings.GetProperty("StoryEnabled");
            var before = (bool)enabled.GetValue(null);
            enabled.SetValue(null, false);
            try
            {
                Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
                Assert.That(State, Is.EqualTo("Play"), "도입 스토리 없이 바로 시작한다");
                Assert.That(Get<bool>(story, "IsShowing"), Is.False);
                Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul")); Call(story, "LateUpdate");
                Assert.That(Get<bool>(story, "IsShowing"), Is.False, "첫 빙의 스토리도 건너뛴다");
                Assert.That(Call(flow, "Clear"), Is.EqualTo(true));
                Assert.That(State, Is.EqualTo("Clear"), "엔딩 없이 결과 화면으로 간다");
            }
            finally { enabled.SetValue(null, before); }
        }

        [Serializable] private sealed class StoryLine { public string speaker, text; }
        [Serializable] private sealed class CutId { public string id, label; public StoryLine[] lines; }
        [Serializable] private sealed class PixelGlyph { public string character, bits; public int w, h; }
        [Serializable] private sealed class CutList { public CutId[] cuts; public string[] palette; public PixelGlyph[] glyphs; }

        // 리뷰(#641): Resources 안의 파일은 쓰지 않아도 빌드에 들어간다. 카탈로그에 있는 컷만 남아 있어야 한다.
        [Test] public void StoryResourcesContainOnlyCatalogueCuts()
        {
            var catalogue = JsonUtility.FromJson<CutList>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            var expected = catalogue.cuts.Select(c => c.id).Concat(new[] { "Catalogue" });
            var actual = Resources.LoadAll<TextAsset>("StoryCutscenes").Select(a => a.name);
            Assert.That(actual, Is.EquivalentTo(expected));
        }

        [Test] public void ApprovedFramesAndEveryDialogueGlyphAreComplete()
        {
            var catalogue = JsonUtility.FromJson<CutList>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            CollectionAssert.AreEqual(new[] {
                "lost_path", "same_tree", "passing_nights", "last_sleep", "awakening", "refusal",
                "possession", "discovery", "interception", "collapse", "warden", "inspector", "hunter",
                "hunter_defeated", "no_collector", "afterlife_escape", "victims_return", "soul_retribution", "still_running"
            }, catalogue.cuts.Select(c => c.id).ToArray());
            Assert.That(catalogue.palette.Length, Is.InRange(1, 256));
            var glyphs = catalogue.glyphs.ToDictionary(g => g.character[0]);
            foreach (var glyph in glyphs.Values) Assert.That(glyph.bits.Length, Is.EqualTo(glyph.w * glyph.h), glyph.character);
            var view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            for (var index = 0; index < catalogue.cuts.Length; index++)
            {
                var cut = catalogue.cuts[index];
                using (var packed = new MemoryStream(Resources.Load<TextAsset>("StoryCutscenes/" + cut.id).bytes))
                using (var gzip = new GZipStream(packed, CompressionMode.Decompress))
                using (var decoded = new MemoryStream())
                {
                    gzip.CopyTo(decoded);
                    var pixels = decoded.ToArray();
                    Assert.That(pixels.Length, Is.EqualTo(320 * 180), cut.id + " must contain the approved static frame");
                    Assert.That(pixels.All(p => p < catalogue.palette.Length), Is.True, cut.id + " palette index");
                }
                foreach (var ch in cut.label.Concat(cut.lines.SelectMany(l => l.speaker + l.text)))
                    Assert.That(glyphs.ContainsKey(ch), Is.True, cut.id + " missing glyph: " + ch);
                Call(view, "Show", index);
                for (var line = 0; line < cut.lines.Length; line++) Call(view, "Draw", 999f, line, 999f);
            }
        }

        private object Field(object target, string name) => target.GetType().GetField(name, Flags).GetValue(target);
        private void SetField(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
        private Component View => (Component)Field(story, "screen");
        private UnityEngine.UI.Image Illustration => (UnityEngine.UI.Image)Field(View, "illustration");

        private ScriptableObject Body(string id)
        {
            var body = ScriptableObject.CreateInstance(Find("Player.BodyDefinition"));
            SetField(body, "id", id); temporaryArt.Add(body); return body;
        }

        private Dictionary<string, Sprite> InstallDistinctArt()
        {
            var art = Object.Instantiate(Resources.Load<ScriptableObject>("FirstPossessionCutsceneArt"));
            temporaryArt.Add(art);
            var sprites = new Dictionary<string, Sprite>();
            foreach (var entry in (Array)Field(art, "bodies"))
            {
                foreach (var pair in new[] { new[] { "possession", "illustration" }, new[] { "discovery", "discoveryIllustration" }, new[] { "interception", "interceptionIllustration" } })
                {
                    var texture = new Texture2D(2, 2);
                    texture.SetPixels(Enumerable.Repeat(Color.red, 4).ToArray()); texture.Apply();
                    var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * .5f);
                    temporaryArt.Add(sprite); temporaryArt.Add(texture);
                    sprites.Add((string)Field(entry, "bodyId") + ":" + pair[0], sprite);
                    SetField(entry, pair[1], sprite);
                }
            }
            SetField(story, "possessionArt", art);
            return sprites;
        }

        [TestCase("knight")] [TestCase("mage")] [TestCase("assassin")] [TestCase("golem")]
        public void FirstPossessionSelectsActualBodyAndKeepsItWhileQueued(string id)
        {
            var sprites = InstallDistinctArt();
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            var selection = Enum.Parse(Find("Core.PauseReason"), "Selection");
            var fromSoul = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            var fromBody = Enum.Parse(Find("Player.PossessionKind"), "FromBody");
            Call(flow, "Pause", selection);
            Call(story, "OnPossessed", Body(id), fromSoul);
            Call(story, "OnPossessed", Body(id == "mage" ? "golem" : "mage"), fromBody);
            Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False, "선택창 종료를 기다린다");
            Call(flow, "Resume", selection); Call(story, "LateUpdate");
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Assert.That(Illustration.enabled, Is.True);
            Assert.That(Illustration.sprite, Is.SameAs(sprites[id + ":possession"]), "후속 빙의가 최초 몸 정보를 덮어쓰면 안 된다");
            var pixels = ((Texture2D)Field(View, "texture")).GetPixels32();
            Assert.That(pixels[(179 - 80) * 320 + 160].a, Is.EqualTo(0), "Sprite 배경을 가리지 않는다");
            Assert.That(pixels[(179 - 140) * 320 + 160].a, Is.EqualTo(255), "대사창은 불투명하게 유지한다");
            AssertBodySequence(id, sprites);
            Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", Body(id), fromBody); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False, "같은 런에서는 한 번만 표시한다");
        }

        [TestCase("knight")] [TestCase("mage")] [TestCase("assassin")] [TestCase("golem")]
        public void RestartForgetsFirstBodyAndSelectsNewFirstPossession(string id)
        {
            var sprites = InstallDistinctArt();
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", Body(id == "mage" ? "golem" : "mage"), kind);
            Call(story, "LateUpdate"); Call(story, "SkipCurrentStory");
            Call(flow, "GameOver"); Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Assert.That(Field(story, "firstPossessedBody"), Is.Null, "새 런 요청이 몸 정보도 초기화한다");
            Call(story, "OnPossessed", Body(id), kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Assert.That(Illustration.sprite, Is.SameAs(sprites[id + ":possession"]));
            AssertBodySequence(id, sprites);
        }

        private void AssertBodySequence(string id, Dictionary<string, Sprite> sprites)
        {
            foreach (var cut in new[] { "possession", "discovery", "interception" })
            {
                Assert.That((string)Field(Get<object>(View, "Current"), "id"), Is.EqualTo(cut));
                Assert.That(Illustration.sprite, Is.SameAs(sprites[id + ":" + cut]), id + ":" + cut);
                Assert.That(Illustration.material.shader.name, Is.EqualTo("SoulShift/UI/StoryIllustrationPixel"));
                var pixels = ((Texture2D)Field(View, "texture")).GetPixels32();
                Assert.That(pixels[(179 - 9) * 320 + 12].a, Is.Zero, "장면 라벨이 배경을 가리지 않는다");
                Assert.That(pixels[(179 - 10) * 320 + 260].a, Is.EqualTo(255), "SKIP 버튼 유지");
                if (cut != "possession")
                {
                    var bodyNames = new Dictionary<string, string> { { "knight", "기사" }, { "mage", "마법사" }, { "assassin", "암살자" }, { "golem", "골렘" } };
                    Assert.That(Call(View, "GetSpeaker", 0), Is.Not.EqualTo(bodyNames[id]), "빙의한 몸이 자기 자신을 추궁하지 않는다");
                }
                var index = Get<int>(story, "CurrentCut");
                for (var i = 0; i < 12 && Get<int>(story, "CurrentCut") == index && Get<bool>(story, "IsShowing"); i++) Call(story, "Advance");
            }
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [TestCase("knight")] [TestCase("mage")] [TestCase("assassin")] [TestCase("golem")]
        public void MissingFollowupArtKeepsSameBodyAndDoesNotLeakIntoOtherCuts(string id)
        {
            var art = Object.Instantiate(Resources.Load<ScriptableObject>("FirstPossessionCutsceneArt"));
            temporaryArt.Add(art);
            var entry = Call(art, "Find", Body(id));
            SetField(entry, "discoveryIllustration", null); SetField(entry, "interceptionIllustration", null);
            foreach (var cut in new[] { "discovery", "interception" })
                Assert.That(Call(entry, "IllustrationFor", cut), Is.SameAs(Field(entry, "illustration")));
            Assert.That(Call(entry, "IllustrationFor", "awakening"), Is.Null);
            Assert.That(Call(entry, "IllustrationFor", "hunter"), Is.Null);
            foreach (var index in new[] { 7, 8 })
            {
                Call(View, "Show", index, entry); Call(View, "Draw", 0f, 0, 0f);
                Assert.That(Illustration.sprite, Is.SameAs(Field(entry, "illustration")));
            }
            Call(View, "Show", 0, entry);
            Assert.That(Illustration.enabled, Is.False);
        }

        [Test] public void IllustrationShaderUsesNativeStoryPixels()
        {
            var shader = Resources.Load<Shader>("StoryIllustrationPixel");
            Assert.That(shader, Is.Not.Null);
            Assert.That(UnityEditor.ShaderUtil.ShaderHasError(shader), Is.False);
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("GPU 픽셀 검사는 그래픽 장치가 있는 Editor에서 실행한다.");
            var source = new Texture2D(640, 360, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var readback = new Texture2D(640, 360, TextureFormat.RGBA32, false);
            var material = new Material(shader);
            var target = RenderTexture.GetTemporary(640, 360, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                var colors = new Color32[640 * 360];
                for (var y = 0; y < 360; y++) for (var x = 0; x < 640; x++)
                    colors[y * 640 + x] = new Color32((byte)(32 + x % 4 * 64), (byte)(32 + y % 4 * 64), 100, 255);
                source.SetPixels32(colors); source.Apply();
                Graphics.Blit(source, target, material);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); readback.Apply();
                var pixels = readback.GetPixels32();
                for (var y = 0; y < 360; y += 2) for (var x = 0; x < 640; x += 2)
                {
                    var p = pixels[y * 640 + x];
                    Assert.That(pixels[y * 640 + x + 1], Is.EqualTo(p));
                    Assert.That(pixels[(y + 1) * 640 + x], Is.EqualTo(p));
                    Assert.That(pixels[(y + 1) * 640 + x + 1], Is.EqualTo(p));
                }
                Assert.That(pixels[0], Is.Not.EqualTo(pixels[2]), "단색 출력으로 검사를 통과하면 안 된다");
            }
            finally
            {
                RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(source); Object.DestroyImmediate(readback); Object.DestroyImmediate(material);
            }
        }
        [Test] public void SceneLabelsAreMetadataAndNeverRendered()
        {
            for (var index = 0; index < Get<int>(View, "CutCount"); index++)
            {
                Call(View, "Show", index); Call(View, "Draw", 0f, 0, 0f);
                var before = ((Texture2D)Field(View, "texture")).GetPixels32();
                var cut = Get<object>(View, "Current");
                var label = Field(cut, "label");
                try
                {
                    SetField(cut, "label", "ZZZZZZZZZZZZZZZZZZZZZZZZZZZZZZ");
                    Call(View, "Draw", 0f, 0, 0f);
                    CollectionAssert.AreEqual(before, ((Texture2D)Field(View, "texture")).GetPixels32(), "라벨 출력 금지: " + index);
                }
                finally { SetField(cut, "label", label); }
            }
        }
        [TestCase(null)] [TestCase("unknown")] [TestCase("mage")]
        public void MissingIllustrationUsesExistingPossessionFrame(string id)
        {
            // 실제 아트 등록 여부와 독립적으로 누락 상태를 재현한다.
            var missingArt = Object.Instantiate(Resources.Load<ScriptableObject>("FirstPossessionCutsceneArt"));
            temporaryArt.Add(missingArt);
            foreach (var entry in (Array)Field(missingArt, "bodies")) SetField(entry, "illustration", null);
            SetField(story, "possessionArt", missingArt);
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(story, "OnPossessed", id == null ? null : Body(id), kind); Call(story, "LateUpdate");
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Assert.That(Illustration.enabled, Is.False);
            var actual = ((Texture2D)Field(View, "texture")).GetPixels32();
            Call(View, "Show", 6); Call(View, "Draw", 0f, 0, 0f);
            CollectionAssert.AreEqual(actual, ((Texture2D)Field(View, "texture")).GetPixels32());
        }

        [Test] public void DefaultArtContainsFourDistinctIllustrationsAndFallbackFrames()
        {
            var art = Resources.Load<ScriptableObject>("FirstPossessionCutsceneArt");
            Assert.That(art, Is.Not.Null);
            var entries = (Array)Field(art, "bodies");
            Assert.That(entries.Length, Is.EqualTo(4));
            var illustrations = new HashSet<Sprite>();
            foreach (var id in new[] { "knight", "mage", "assassin", "golem" })
            {
                var entry = Call(art, "Find", Body(id));
                Assert.That(entry, Is.Not.Null, id);
                foreach (var cut in new[] { "possession", "discovery", "interception" })
                {
                    var sprite = Call(entry, "IllustrationFor", cut) as Sprite;
                    Assert.That(sprite, Is.Not.Null, id + ":" + cut + " 일러스트 누락");
                    Assert.That(illustrations.Add(sprite), Is.True, id + ":" + cut + " 그림 중복");
                }
                Assert.That(Field(entry, "placeholder"), Is.SameAs(Resources.Load<TextAsset>("StoryCutscenes/possession")));
            }
            Assert.That(Call(art, "Find", Body("unknown")), Is.Null);
            Assert.That(Call(art, "Find", new object[] { null }), Is.Null);
        }

        [Test] public void FirstPossessionFirstLineMatchesBodyAndUsesOnlyFontGlyphs()
        {
            var catalogue = JsonUtility.FromJson<CutList>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            var glyphs = catalogue.glyphs.ToDictionary(g => g.character[0]);
            var firstLine = Find("UI.Story.FirstPossessionCutsceneArt").GetMethod("FirstLine");
            var lines = new[] { "knight", "mage", "assassin", "golem", "unknown" }
                .Select(id => (string)firstLine.Invoke(null, new object[] { id == "unknown" ? null : Body(id) })).ToArray();
            Assert.That(lines[0], Does.Contain("갑옷"));
            Assert.That(lines.Skip(1).Any(l => l.Contains("갑옷")), Is.False, "기사 이외의 몸은 갑옷 대사가 나오면 안 된다");
            Assert.That(lines.Distinct().Count(), Is.EqualTo(lines.Length));
            foreach (var line in lines)
                foreach (var ch in line) Assert.That(glyphs.ContainsKey(ch), Is.True, line + " missing glyph: " + ch);
        }

        // 리뷰(#753): 화자 이름의 글자도 컷씬 비트맵 글꼴에 있어야 한다(없으면 ?로 표시된다).
        [Test] public void FirstPossessionSpeakerNamesUseOnlyFontGlyphs()
        {
            var catalogue = JsonUtility.FromJson<CutList>(Resources.Load<TextAsset>("StoryCutscenes/Catalogue").text);
            var glyphs = catalogue.glyphs.ToDictionary(g => g.character[0]);
            var art = Resources.Load<ScriptableObject>("FirstPossessionCutsceneArt");
            var bodies = (System.Collections.IEnumerable)art.GetType().GetField("bodies", Flags).GetValue(art);
            var checkedNames = 0;
            foreach (var entry in bodies)
                foreach (var field in new[] { "discoverySpeaker", "interceptionSpeaker" })
                {
                    var name = (string)entry.GetType().GetField(field).GetValue(entry);
                    if (string.IsNullOrEmpty(name)) continue;
                    checkedNames++;
                    foreach (var ch in name) Assert.That(glyphs.ContainsKey(ch), Is.True, field + " '" + name + "' missing glyph: " + ch);
                }
            Assert.That(checkedNames, Is.GreaterThan(0), "화자 설정이 하나도 없으면 이 시험이 아무것도 보지 않는다");
        }

        [Test] public void FirstPossessionShowsDiscoveryAndInterceptionBeforeResuming()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            var seen = new List<int>();
            for (var steps = 0; Get<bool>(story, "IsShowing") && steps < 20; steps++)
            {
                var cut = Get<int>(story, "CurrentCut");
                if (!seen.Contains(cut)) seen.Add(cut);
                Assert.That(State, Is.EqualTo("Pause"), "The entire first-possession story owns its pause");
                Call(story, "Advance");
            }
            CollectionAssert.AreEqual(new[] { 6, 7, 8 }, seen);
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False, "Only the first possession opens this story");
        }

        [Test] public void EverySceneAnimatesWhileDialoguePixelsStayStill()
        {
            var view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            var texture = (Texture2D)view.GetType().GetField("texture", Flags).GetValue(view);
            for (var cut = 0; cut < 19; cut++)
            {
                Call(view, "Show", cut); Call(view, "Draw", 0f, 0, 999f);
                var opening = texture.GetPixels32();
                Call(view, "Draw", .7f, 0, 999f);
                var animated = texture.GetPixels32();
                var changed = 0;
                for (var y = 21; y < 131; y++)
                for (var x = 0; x < 320; x++)
                    if (!opening[(179 - y) * 320 + x].Equals(animated[(179 - y) * 320 + x])) changed++;
                Assert.That(changed, Is.GreaterThan(16), "Scene must have visible motion: " + cut);
                for (var y = 133; y < 176; y++)
                for (var x = 10; x < 310; x++)
                    Assert.That(animated[(179 - y) * 320 + x], Is.EqualTo(opening[(179 - y) * 320 + x]),
                        "Motion must not shift or shimmer dialogue pixels: " + cut);
            }
        }

        [Test] public void CaptureNativeFontAndMotionForVisualReview()
        {
            var view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            var texture = (Texture2D)view.GetType().GetField("texture", Flags).GetValue(view);
            const string directory = "reports/StoryCutscenes_Approved19/Visuals";
            Directory.CreateDirectory(directory);
            for (var cut = 0; cut < 19; cut++)
            {
                Call(view, "Show", cut);
                var current = Get<object>(view, "Current");
                var lines = (Array)current.GetType().GetField("lines").GetValue(current);
                for (var line = 0; line < lines.Length; line++)
                {
                    Call(view, "Draw", .7f, line, 999f);
                    File.WriteAllBytes(directory + "/cut_" + cut.ToString("00") + "_line_" + line.ToString("00") + ".png", texture.EncodeToPNG());
                }
            }
            foreach (var cut in new[] { 4, 6, 7, 18 })
            {
                var framesDirectory = directory + "/motion_" + cut.ToString("00");
                Directory.CreateDirectory(framesDirectory);
                Call(view, "Show", cut);
                for (var frame = 0; frame < 40; frame++)
                {
                    Call(view, "Draw", frame / 10f, 0, 999f);
                    File.WriteAllBytes(framesDirectory + "/frame_" + frame.ToString("000") + ".png", texture.EncodeToPNG());
                }
            }
        }

        [Test] public void EndingShowsStillRunningBeforeClearResults()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory"); Call(flow, "Clear");
            var seen = new List<int>();
            for (var steps = 0; Get<bool>(story, "IsShowing") && steps < 70; steps++)
            {
                var cut = Get<int>(story, "CurrentCut");
                if (!seen.Contains(cut)) seen.Add(cut);
                Assert.That(State, Is.EqualTo("Pause"));
                Call(story, "Advance");
            }
            CollectionAssert.AreEqual(new[] { 13, 14, 15, 16, 17, 18 }, seen);
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Clear"));
        }

        [Test] public void StartWaitsForIntroAndSkipStartsClockState()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Start"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void ClearWaitsForEntireEndingAndSkipReachesResults()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(flow, "Clear");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(13));
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Clear"));
        }

        [Test] public void SkipOnlyReleasesStoryPause()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul")); Call(story, "LateUpdate");
            var reason = Enum.Parse(Find("Core.PauseReason"), "Selection");
            Call(flow, "Pause", reason);
            Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "IsPausedFor", reason), Is.EqualTo(true));
            Call(flow, "Resume", reason);
            Assert.That(State, Is.EqualTo("Play"));
        }

        // 2026-12-04 결정: 보스 등장 전체 화면 컷(10~12번)은 더 이상 띄우지 않는다. 시각 구독 자체가 없어야 한다.
        [Test] public void NoBossArrivalFullScreenCutIsEverShown()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Assert.That(story.GetType().GetMethod("OnBossTimeReached", all), Is.Null);
            Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void RestartResetsFirstPossessionStoryHistory()
        {
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate"); Call(story, "SkipCurrentStory");
            Call(flow, "GameOver"); Call(flow, "StartGame");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
        }

        [Test] public void TitleCancelsPendingStoryWithoutRestartingRun()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul"));
            Call(flow, "BackToStart"); Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Start"));
        }

        [Test] public void FirstPossessionWaitsForSelectionAndOnlyShowsOnce()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            var selection = Enum.Parse(Find("Core.PauseReason"), "Selection");
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(flow, "Pause", selection);
            Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Call(flow, "Resume", selection); Call(story, "LateUpdate");
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Call(story, "SkipCurrentStory"); Call(story, "OnPossessed", null, kind); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        // 2026-12-04 결정: 몸 붕괴 경고 컷씬(9번)은 띄우지 않는다. 붕괴 값 구독 자체가 없어야 한다.
        [Test] public void CollapseDoesNotOpenAnyStory()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Assert.That(story.GetType().GetMethod("OnCollapseChanged", all), Is.Null);
            Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        // #673 리뷰: 사망 대기 중에 컷이 열리면 정지가 슬로우를 끊고, 결과 화면이 컷 입력을 기다린다.
        [Test] public void QueuedStoryDoesNotStartWhileDefeatIsPending()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul"));
            Assert.That(Call(flow, "RequestDefeat"), Is.True);
            Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void DisabledControllerNeverTakesStoryPause()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            ((Behaviour)story).enabled = false;
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul")); Call(story, "LateUpdate");
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
        }

        [Test] public void EnterAdvanceCompletesAllIntroDialogueBeforeStarting()
        {
            Call(flow, "StartGame");
            for (var i = 0; i < 40 && Get<bool>(story, "IsShowing"); i++) Call(story, "Advance");
            Assert.That(Get<bool>(story, "IsShowing"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [Test] public void MouseClicksNeverAdvanceOrSkipStory()
        {
            Call(flow, "StartGame");
            Canvas.ForceUpdateCanvases();
            var view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
            var frame = (RectTransform)view.GetType().GetField("frame", Flags).GetValue(view);
            var point = frame.TransformPoint(new Vector3(frame.rect.width * (285f / 320 - .5f), frame.rect.height * (.5f - 170f / 180), 0));
            var input = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, point),
                button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
            };
            var cut = Get<int>(story, "CurrentCut");
            // 스킵 버튼(#699, 오른쪽 위) 밖은 어디를 클릭해도 대사가 넘어가거나 스토리가 끝나지 않는다. 진행은 키보드(Enter·Space)만 받는다.
            Call(view, "OnPointerClick", input); Call(story, "LateUpdate");
            input.position = new Vector2(Screen.width * .5f, Screen.height * .5f);
            Call(view, "OnPointerClick", input); Call(story, "LateUpdate");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(cut));
            Call(story, "Advance");
            Assert.That(Get<bool>(story, "IsShowing"), Is.True, "키보드 입력은 그대로 대사를 진행한다");
        }

        [Test] public void EndingCompletionSurvivesAnotherPauseOwner()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory"); Call(flow, "Clear");
            var developer = Enum.Parse(Find("Core.PauseReason"), "DeveloperTool");
            Call(flow, "Pause", developer); Call(story, "SkipCurrentStory");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "IsPausedFor", developer), Is.EqualTo(true));
            Call(flow, "Resume", developer); Call(story, "LateUpdate");
            Assert.That(State, Is.EqualTo("Clear"));
        }
    }
}
#endif
