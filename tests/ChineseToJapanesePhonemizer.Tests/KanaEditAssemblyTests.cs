extern alias KanaEdit;

using System.Reflection;
using OpenUtau.Core.Editing;
using OpenUtau.Plugin.Builtin;

// 转谐音的入口在单独的 DLL 里（不与音素器混编），这里用外部别名单独取它，
// 避免和音素器 DLL 里的同名共享类型撞车。
using KanaTrackEdit = KanaEdit::OpenUtau.Plugin.Builtin.Zh2JaKanaTrackEdit;
using KanaSelectionEdit = KanaEdit::OpenUtau.Plugin.Builtin.Zh2JaKanaSelectionEdit;

namespace ChineseToJapanesePhonemizer.Tests;

/// <summary>
/// 转谐音 DLL 的接口约定：OpenUtau 只会实例化「公开、非抽象、有无参构造」
/// 的 BatchEdit 实现，这里锁死这一点，免得哪天改成带参数的构造函数后在界面里消失。
/// </summary>
public class KanaEditAssemblyTests {

    private static Assembly EditAssembly => typeof(KanaTrackEdit).Assembly;

    public static TheoryData<Type> EditTypes => new() {
        typeof(KanaTrackEdit),
        typeof(KanaSelectionEdit),
    };

    [Theory]
    [MemberData(nameof(EditTypes))]
    public void EditType_IsUsableByHost(Type type) {
        Assert.True(type.IsPublic);
        Assert.False(type.IsAbstract);
        Assert.True(typeof(BatchEdit).IsAssignableFrom(type));
        Assert.NotNull(type.GetConstructor(Type.EmptyTypes));
    }

    [Theory]
    [MemberData(nameof(EditTypes))]
    public void MenuName_IsNotEmpty(Type type) {
        var edit = (BatchEdit)Activator.CreateInstance(type)!;
        Assert.False(string.IsNullOrWhiteSpace(edit.Name));
        Assert.Contains("谐音", edit.Name);
    }

    [Fact]
    public void TrackEdit_ComesFromItsOwnAssembly() {
        // 音素器 DLL 里不能出现 BatchEdit 子类：旧版 OpenUtau 没有这个接口，
        // 一旦混在同一个 DLL 里，整份音素器都会加载失败。
        Assert.NotEqual(typeof(OpenUtau.Plugin.Builtin.ChineseToJapanesePhonemizer).Assembly, EditAssembly);
    }
}
