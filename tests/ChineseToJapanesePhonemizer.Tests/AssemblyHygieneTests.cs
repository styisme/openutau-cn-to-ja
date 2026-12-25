using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace ChineseToJapanesePhonemizer.Tests;

/// <summary>
/// 编译产物「程序集卫生」检查。
///
/// 背景：v2.3.1 在 OpenUtau Mobile 上完全不可用，原因是 UiCompat 里用了
/// Environment.OSVersion.Platform != PlatformID.Win32NT。
/// System.PlatformID 在 .NET 上是由 System.Runtime 门面转发到
/// System.Runtime.Extensions 的类型，而 .NET for Android 的应用运行时里没有这个
/// 转发目标，JIT 编译引用它的方法时直接抛 TypeLoadException，
/// 这个异常在方法体内无法捕获，SetSinger 整体失败。
///
/// 所以这里直接把「编译产物不得再引用 System.PlatformID」钉成测试，
/// 以后谁再写回去，CI 会立刻红。
/// </summary>
public class AssemblyHygieneTests {

    private static string PluginDllPath =>
        Path.Combine(AppContext.BaseDirectory, "MyZHtoJAPlugin.dll");

    [Fact]
    public void CompiledPlugin_Exists() {
        Assert.True(File.Exists(PluginDllPath),
            $"找不到编译产物：{PluginDllPath}");
    }

    [Fact]
    public void CompiledPlugin_DoesNotReferenceSystemPlatformID() {
        using var fs = File.OpenRead(PluginDllPath);
        using var pe = new PEReader(fs);
        var md = pe.GetMetadataReader();

        var offenders = new List<string>();
        foreach (var handle in md.TypeReferences) {
            var tr = md.GetTypeReference(handle);
            string full = md.GetString(tr.Namespace) + "." + md.GetString(tr.Name);
            if (full == "System.PlatformID") {
                offenders.Add(full);
            }
        }

        Assert.True(offenders.Count == 0,
            "编译产物仍引用 System.PlatformID：该类型在 .NET for Android 上无法解析，" +
            "会让音素器在 OpenUtau Mobile 上抛 TypeLoadException。请改用 OperatingSystem.IsWindows()。");
    }

    [Fact]
    public void CompiledPlugin_DoesNotUseEnvironmentOsVersion() {
        using var fs = File.OpenRead(PluginDllPath);
        using var pe = new PEReader(fs);
        var md = pe.GetMetadataReader();

        var offenders = new List<string>();
        foreach (var handle in md.MemberReferences) {
            var mr = md.GetMemberReference(handle);
            string name = md.GetString(mr.Name);
            if (name == "get_OSVersion") {
                offenders.Add(name);
            }
        }

        Assert.True(offenders.Count == 0,
            "不要用 Environment.OSVersion 判断平台（它会连带拖入 System.PlatformID）。" +
            "请改用 OperatingSystem.IsWindows()。");
    }
}
