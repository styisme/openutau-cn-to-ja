using System.Runtime.CompilerServices;
using OpenUtau.Core.Ustx;
using OpenUtau.Plugin.Builtin;
using Phonemizer = OpenUtau.Plugin.Builtin.ChineseToJapanesePhonemizer;

namespace ChineseToJapanesePhonemizer.Tests;

/// <summary>
/// v2.4.0：纯罗马音标注音源（ka / a k a / a R）的兼容性测试。
/// </summary>
public class RomajiFallbackTests {

    // ================= 一、假名 → 罗马音变体（纯逻辑） =================

    [Theory]
    [InlineData("か", "ka")]
    [InlineData("お", "o")]
    [InlineData("ん", "n")]
    [InlineData("みゃ", "mya")]
    [InlineData("し", "shi")]
    [InlineData("じ", "ji")]
    public void ToRomajiCandidates_PrefersStandardSpelling(string kana, string expectedFirst) {
        var candidates = Zh2JaCore.ToRomajiCandidates(kana);
        Assert.NotEmpty(candidates);
        Assert.Equal(expectedFirst, candidates[0]);
    }

    [Fact]
    public void ToRomajiCandidates_KeepsSpacedForm() {
        var candidates = Zh2JaCore.ToRomajiCandidates("か");
        Assert.Contains("ka", candidates);
        // VCV 音源常把 ka 写成 "k a"
        Assert.Contains("k a", candidates);
    }

    [Fact]
    public void ToRomajiCandidates_KeepsAmbiguousAlternatives() {
        Assert.Contains("zi", Zh2JaCore.ToRomajiCandidates("じ"));
        Assert.Contains("si", Zh2JaCore.ToRomajiCandidates("し"));
        Assert.Contains("tu", Zh2JaCore.ToRomajiCandidates("つ"));
        Assert.Contains("o", Zh2JaCore.ToRomajiCandidates("を"));
    }

    [Fact]
    public void ToRomajiCandidates_MatchesAllHiraganaInTable() {
        // RomajiToKana 里的每个假名都应该能反查回罗马音
        foreach (var kana in Zh2JaCore.KanaToRomaji.Keys) {
            Assert.NotEmpty(Zh2JaCore.ToRomajiCandidates(kana));
        }
    }

    [Theory]
    [InlineData("ア")]
    [InlineData("R")]
    [InlineData("-")]
    [InlineData("")]
    public void ToRomajiCandidates_UnknownChars_ReturnsEmpty(string kana) {
        Assert.Empty(Zh2JaCore.ToRomajiCandidates(kana));
    }

    [Fact]
    public void ExpandAliasVariants_YieldsRomajiForKana() {
        var variants = Zh2JaCore.ExpandAliasVariants("か", null, true).ToList();
        Assert.Contains("ka", variants);
        Assert.DoesNotContain("か", variants);
    }

    [Fact]
    public void ExpandAliasVariants_KeepsVcvPrefix() {
        var variants = Zh2JaCore.ExpandAliasVariants("a か", null, true).ToList();
        Assert.Contains("a ka", variants);
        Assert.Contains("a k a", variants);
    }

    [Fact]
    public void ExpandAliasVariants_ConvertsEverySegmentOfEnding() {
        // 拖尾 a R / a - 属于多段别名，必须逐段降级
        Assert.Contains("a R", Zh2JaCore.ExpandAliasVariants("あ R", null, true).ToList());
        Assert.Contains("a -", Zh2JaCore.ExpandAliasVariants("あ -", null, true).ToList());
    }

    [Fact]
    public void ExpandAliasVariants_HandlesHyphenAndWildcardDecorations() {
        Assert.Contains("-ka", Zh2JaCore.ExpandAliasVariants("-か", null, true).ToList());
        Assert.Contains("* ka", Zh2JaCore.ExpandAliasVariants("* か", null, true).ToList());
    }

    [Fact]
    public void ExpandAliasVariants_OverridesComeFirst() {
        var overrides = new Dictionary<string, List<string>> { { "か", new List<string> { "za" } } };
        var variants = Zh2JaCore.ExpandAliasVariants("a か", overrides, true).ToList();
        Assert.Equal("a za", variants[0]);
        Assert.Contains("a ka", variants);
    }

    [Fact]
    public void ExpandAliasVariants_RomajiFallbackCanBeDisabled() {
        Assert.Empty(Zh2JaCore.ExpandAliasVariants("か", null, false));
        var overrides = new Dictionary<string, List<string>> { { "か", new List<string> { "za" } } };
        Assert.Equal(new[] { "za" }, Zh2JaCore.ExpandAliasVariants("か", overrides, false));
    }

    // ================= 二、音素器真实匹配（假歌手） =================

    [Fact]
    public void PickAlias_RomajiBank_GetsRomajiAlias() {
        var phonemizer = CreatePhonemizer("ka", "o", "a");
        Assert.Equal("ka", phonemizer.PickAliasForTest(60, "か"));
    }

    [Fact]
    public void PickAlias_VcvRomajiBank_KeepsPrefix() {
        var phonemizer = CreatePhonemizer("a k a", "a o");
        Assert.Equal("a k a", phonemizer.PickAliasForTest(60, "a か"));
    }

    [Fact]
    public void PickAlias_KanaBank_StillPrefersKana() {
        var phonemizer = CreatePhonemizer("か", "ka");
        Assert.Equal("か", phonemizer.PickAliasForTest(60, "か"));
    }

    [Fact]
    public void PickAlias_NoMatchFallsBackToLastCandidate() {
        var phonemizer = CreatePhonemizer();
        Assert.Equal("か", phonemizer.PickAliasForTest(60, "- か", "か"));
    }

    [Fact]
    public void BuildEndingPhonemes_RomajiBank_GetsRomajiEnding() {
        var phonemizer = CreatePhonemizer("a R");
        Assert.Equal(new[] { "a R" }, phonemizer.BuildEndingPhonemes("あ", 60, null));
    }

    [Fact]
    public void BuildEndingPhonemes_RomajiBank_GetsRomajiConsonantEnding() {
        var phonemizer = CreatePhonemizer("a k");
        Assert.Equal(new[] { "a k" }, phonemizer.BuildEndingPhonemes("あ", 60, new[] { "k" }));
    }

    [Fact]
    public void BuildEndingPhonemes_KanaBank_Unchanged() {
        var phonemizer = CreatePhonemizer("あ R");
        Assert.Equal(new[] { "あ R" }, phonemizer.BuildEndingPhonemes("あ", 60, null));
    }

    // ================= 三、测试用假歌手 =================

    private static Phonemizer CreatePhonemizer(params string[] aliases) {
        var phonemizer = new Phonemizer();
        phonemizer.SetSinger(new FakeSinger(aliases));
        return phonemizer;
    }

    /// <summary>只提供 oto 别名集合的假歌手，用来模拟不同标注方式的音源。</summary>
    private sealed class FakeSinger : USinger {
        private readonly HashSet<string> aliases;

        public FakeSinger(IEnumerable<string> aliases) {
            this.aliases = new HashSet<string>(aliases, StringComparer.Ordinal);
            found = true;
            loaded = true;
        }

        public override string Id => "fake-oto-bank";
        public override string Name => "Fake Oto Bank";
        public override USingerType SingerType => USingerType.Classic;
        public override string Location => string.Empty;

        public override bool TryGetOto(string phoneme, out UOto oto) {
            if (!string.IsNullOrEmpty(phoneme) && aliases.Contains(phoneme)) {
                // UOto 的 setter 是私有的，这里只关心「存在」这个事实
                oto = (UOto)RuntimeHelpers.GetUninitializedObject(typeof(UOto));
                return true;
            }
            oto = null!;
            return false;
        }
    }
}
