extern alias KanaEdit;

using System.Collections.Immutable;
using OpenUtau.Core.Doc;
using KanaBatch = KanaEdit::OpenUtau.Plugin.Builtin;

namespace ChineseToJapanesePhonemizer.Tests;

/// <summary>
/// 拆音符逻辑（Doc 模型，OpenUtau 0.1.577.28+）。
/// 直接测纯函数 ApplyEdits，不碰 DocManager / UI，因此可以在任何平台跑。
/// </summary>
public class KanaBatchEditTests {

    private static NoteDoc Note(int position, int duration, string lyric, int tone = 60) =>
        NoteDoc.CreateDefault(tone, position, duration, lyric);

    private static VoicePartDoc Part(params NoteDoc[] notes) =>
        new VoicePartDoc(
            Id: Guid.NewGuid(),
            Name: "Part 1",
            Comment: string.Empty,
            TrackNo: 0,
            Position: 0,
            Duration: notes.Length == 0 ? 480 : notes[^1].End,
            Notes: notes.ToImmutableArray(),
            Curves: ImmutableArray<CurveDoc>.Empty,
            MaskedCurves: ImmutableArray<MaskedCurveDoc>.Empty);

    private static VoicePartDoc Apply(VoicePartDoc part, params (Guid id, string[] moras)[] edits) {
        var map = edits.ToDictionary(e => e.id, e => e.moras);
        return KanaBatch.Zh2JaKanaEditBase.ApplyEdits(part, map);
    }

    [Fact]
    public void SingleMora_OnlyRewritesLyric() {
        var note = Note(0, 480, "你");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "に" }));

        var converted = Assert.Single(result.Notes);
        Assert.Equal("に", converted.Lyric);
        Assert.Equal(480, converted.Duration);
        Assert.Equal(0, converted.Position);
        Assert.Equal(note.Id, converted.Id);
    }

    [Fact]
    public void SingleMora_SameLyric_KeepsNoteInstance() {
        var note = Note(0, 480, "ん");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "ん" }));

        Assert.Same(note, Assert.Single(result.Notes));
    }

    [Fact]
    public void MultipleMoras_SplitEvenly_AndKeepTotalDuration() {
        var note = Note(0, 1200, "你好");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "に", "は", "お" }));

        Assert.Equal(3, result.Notes.Length);
        Assert.Equal(new[] { "に", "は", "お" }, result.Notes.Select(n => n.Lyric));
        Assert.Equal(new[] { 0, 400, 800 }, result.Notes.Select(n => n.Position));
        Assert.Equal(new[] { 400, 400, 400 }, result.Notes.Select(n => n.Duration));
        Assert.Equal(1200, result.Notes.Sum(n => n.Duration));

        // 第一个音符沿用原音符（保留音高），后面是新建音符
        Assert.Equal(note.Id, result.Notes[0].Id);
        Assert.NotEqual(note.Id, result.Notes[1].Id);
        Assert.Equal(note.Tone, result.Notes[1].Tone);
    }

    [Fact]
    public void MultipleMoras_RemainderGoesToFirstNotes() {
        var note = Note(0, 1000, "花");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "ふ", "ぁ" }));

        Assert.Equal(new[] { 500, 500 }, result.Notes.Select(n => n.Duration));

        // 3 个假名 / 1000 tick：余数分给前几个
        var part2 = Part(note);
        var result2 = Apply(part2, (note.Id, new[] { "ふ", "ぁ", "ん" }));
        Assert.Equal(1000, result2.Notes.Sum(n => n.Duration));
        Assert.True(result2.Notes[0].Duration >= result2.Notes[^1].Duration);
    }

    [Fact]
    public void ClearedLyric_WritesEmptyString() {
        var note = Note(0, 480, "，");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "" }));

        Assert.Equal(string.Empty, Assert.Single(result.Notes).Lyric);
    }

    [Fact]
    public void UntouchedNotes_SurviveUnchanged() {
        var keep = Note(0, 480, "hello");
        var convert = Note(480, 480, "好");
        var part = Part(keep, convert);

        var result = Apply(part, (convert.Id, new[] { "は", "お" }));

        Assert.Equal(3, result.Notes.Length);
        var first = result.Notes[0];
        Assert.Same(keep, first);
        Assert.Equal("は", result.Notes[1].Lyric);
        Assert.Equal("お", result.Notes[2].Lyric);
    }

    [Fact]
    public void NotesStaySortedByPosition() {
        var a = Note(0, 480, "好");
        var b = Note(480, 480, "走");
        var part = Part(a, b);

        var result = Apply(part, (a.Id, new[] { "は", "お" }), (b.Id, new[] { "ぞ", "お" }));

        Assert.Equal(4, result.Notes.Length);
        var positions = result.Notes.Select(n => n.Position).ToList();
        Assert.Equal(positions.OrderBy(p => p), positions);
        Assert.Equal(new[] { "は", "お", "ぞ", "お" }, result.Notes.Select(n => n.Lyric));
    }

    [Fact]
    public void ZeroDurationNote_IsLeftAsIs() {
        var note = Note(0, 0, "好");
        var part = Part(note);

        var result = Apply(part, (note.Id, new[] { "は", "お" }));

        Assert.Equal(note.Lyric, Assert.Single(result.Notes).Lyric);
    }

    [Fact]
    public void EmptyEditMap_ReturnsSamePart() {
        var part = Part(Note(0, 480, "好"));

        var result = KanaBatch.Zh2JaKanaEditBase.ApplyEdits(part, new Dictionary<Guid, string[]>());

        Assert.Equal(part.Notes.Length, result.Notes.Length);
    }
}
