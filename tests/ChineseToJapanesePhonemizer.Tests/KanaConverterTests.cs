using OpenUtau.Plugin.Builtin;

namespace ChineseToJapanesePhonemizer.Tests;

/// <summary>
/// 「转换为谐音」核心的测试：输入中文/拼音歌词，输出一个音符一个假名。
/// 期望值全部按默认 zh2ja.yaml（内置表）算出，改动映射表时这些用例会一起失败。
/// </summary>
public class KanaConverterTests {

    private static Zh2JaSettings Settings() => Zh2JaSettings.CreateDefault();

    private static List<KanaNoteResult> Convert(params string[] lyrics) =>
        Zh2JaKanaConverter.ConvertLines(lyrics, new bool[lyrics.Length], Settings());

    private static string Moras(string lyric) {
        var result = Convert(lyric)[0];
        return result.Skip ? "<skip>" : string.Join("|", result.Moras);
    }

    [Theory]
    [InlineData("你", "に")]
    [InlineData("花", "ふぁ")]
    [InlineData("去", "ちゅ")]
    [InlineData("是", "し")]
    [InlineData("这", "じぇ")]
    [InlineData("儿", "あ")]
    [InlineData("嗯", "ん")]
    [InlineData("啊", "あ")]
    public void SingleMora_LyricIsRewrittenInPlace(string lyric, string expected) {
        Assert.Equal(expected, Moras(lyric));
    }

    [Theory]
    [InlineData("好", "は|お")]
    [InlineData("想", "しゃ|ん")]
    [InlineData("走", "ぞ|お")]
    [InlineData("你好", "に|は|お")]
    public void MultiMora_AreSplitIntoOneKanaPerNote(string lyric, string expected) {
        Assert.Equal(expected, Moras(lyric));
    }

    [Theory]
    [InlineData("-")]
    [InlineData("R")]
    [InlineData("+")]
    [InlineData("しゃ")]
    [InlineData("ん")]
    [InlineData("")]
    [InlineData("   ")]
    public void NonConvertibleNotes_AreLeftUntouched(string lyric) {
        Assert.True(Convert(lyric)[0].Skip);
    }

    [Fact]
    public void PhoneticHint_IsRespected() {
        var result = Zh2JaKanaConverter.ConvertLines(new[] { "好" }, new[] { true }, Settings())[0];
        Assert.True(result.Skip);
    }

    [Fact]
    public void PunctuationOnly_ClearsLyric() {
        var result = Convert("，")[0];
        Assert.False(result.Skip);
        Assert.Equal(new[] { "" }, result.Moras);
    }

    [Fact]
    public void UnknownWord_IsKeptAsSingleMora() {
        Assert.Equal("hello", Moras("hello"));
    }

    [Fact]
    public void ToneMarkedPinyin_IsAccepted() {
        Assert.Equal("に", Moras("ni3"));
    }

    [Fact]
    public void PolyphoneContext_IsApplied() {
        // 用自定义规则断言 n-gram 真的生效了，不依赖内置表里某对词的默认读音
        var settings = Settings();
        settings.Polyphones["ni hao"] = "ni he";

        var result = Zh2JaKanaConverter.ConvertLines(
            new[] { "你", "好" }, new bool[2], settings);

        Assert.Equal(new[] { "に" }, result[0].Moras);
        Assert.Equal(new[] { "へ" }, result[1].Moras);
    }

    [Fact]
    public void PolyphoneDecision_CanBeCachedInConfig() {
        var settings = Settings();
        settings.Polyphones["ni hao"] = "ni he";
        settings.PolyphoneDecisions["ni hao"] = false;

        var result = Zh2JaKanaConverter.ConvertLines(
            new[] { "你", "好" }, new bool[2], settings);

        // 否决修正后还是原来的读音
        Assert.Equal(new[] { "に" }, result[0].Moras);
        Assert.Equal(new[] { "は", "お" }, result[1].Moras);
    }

    [Fact]
    public void BuiltInPolyphoneTable_DoesNotBreakContextReading() {
        // 罗马化本身会按上下文读，内置表只做兜底：这里锁住常见词组的最终假名
        var zhanda = Convert("长", "大");
        Assert.Equal(new[] { "じゃ", "ん" }, zhanda[0].Moras);
        Assert.Equal(new[] { "だ" }, zhanda[1].Moras);

        var yinyue = Convert("音", "乐");
        Assert.Equal(new[] { "い", "ん" }, yinyue[0].Moras);
        Assert.Equal(new[] { "ゆ", "え" }, yinyue[1].Moras);
    }

    [Fact]
    public void KanaDetection_Works() {
        Assert.True(Zh2JaKanaConverter.IsAlreadyKana("しゃ"));
        Assert.True(Zh2JaKanaConverter.IsAlreadyKana("カ"));
        Assert.False(Zh2JaKanaConverter.IsAlreadyKana("你"));
        Assert.False(Zh2JaKanaConverter.IsAlreadyKana(""));
    }

    [Theory]
    [InlineData(100, 3, new[] { 34, 33, 33 })]
    [InlineData(10, 3, new[] { 4, 3, 3 })]
    [InlineData(120, 1, new[] { 120 })]
    [InlineData(2, 3, new[] { 1, 1, 1 })]
    [InlineData(0, 2, new[] { 1, 1 })]
    public void SplitDurations_KeepsTotalAndGivesEveryNoteTime(int total, int count, int[] expected) {
        var actual = Zh2JaKanaConverter.SplitDurations(total, count);
        Assert.Equal(expected, actual);
        if (total > 0 && total >= count) {
            Assert.Equal(total, actual.Sum());
        }
    }

    [Fact]
    public void EmptyInput_ReturnsEmptyResult() {
        var results = Zh2JaKanaConverter.ConvertLines(
            Array.Empty<string>(), Array.Empty<bool>(), Settings());
        Assert.Empty(results);
    }
}
