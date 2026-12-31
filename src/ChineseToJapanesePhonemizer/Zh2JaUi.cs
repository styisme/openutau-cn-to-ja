// =====================================================================
// Zh2JaUi —— “有界面可用吗”探测 + 多音字确认框
//
// OpenUtau 是以库的形式加载本插件的，宿主不一定带桌面 UI（无窗口站的
// 环境里创建窗口会直接失败），而且 OpenUtau Mobile（.NET for Android）
// 上连 System.PlatformID 都无法解析。所以：
//   · 平台判断只用 corlib 里的 OperatingSystem.IsWindows()；
//   · 平台判断与 Win32 P/Invoke 都放进 [MethodImpl(NoInlining)] 的独立方法，
//     移动端永远不会 JIT 到任何 P/Invoke；
//   · try/catch 放在调用方，最坏退化成“没有 UI”，绝不影响音素器本身。
// 音素器和转谐音功能都复用这一份探测。
// =====================================================================

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Serilog;

namespace OpenUtau.Plugin.Builtin {

    internal static class Zh2JaUi {

        private static int _state = -1;
        private static readonly object _lock = new();

        /// <summary>当前进程能不能弹窗（Windows 桌面且拿到窗口站）。</summary>
        public static bool Available {
            get {
                if (_state >= 0) return _state == 1;
                lock (_lock) {
                    if (_state >= 0) return _state == 1;
                    _state = Check() ? 1 : 0;
                    return _state == 1;
                }
            }
        }

        // 注意：这个 try 必须包住下面两个方法的「调用」，而不是只包住方法体。
        private static bool Check() {
            try {
                if (!IsWindowsPlatform()) return false;
                return HasWin32WindowStation();
            } catch {
                return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsWindowsPlatform() {
            // OperatingSystem 系列 API 定义在 System.Private.CoreLib，
            // 由 System.Runtime 门面直接转发，Android 上也一定可解析。
            try { return OperatingSystem.IsWindows(); } catch { return false; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HasWin32WindowStation() {
            // 只在 Windows 上被调用；移动端即使被调用也只会拿到
            // DllNotFoundException 并被这里的 catch 吃掉。
            try {
                IntPtr h = LoadLibraryW("user32.dll");
                if (h == IntPtr.Zero) return false;
                FreeLibrary(h);
                return GetProcessWindowStation() != IntPtr.Zero;
            } catch { return false; }
        }

        /// <summary>
        /// 询问一次多音字修正。没有 UI 时直接返回 true（与音素器的历史行为一致）。
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool ConfirmPolyphone(string pattern, string[] original, string[] corrected) {
            if (!Available) return true;

            try {
                string origStr = string.Join(" ", original);
                string corrStr = string.Join(" ", corrected);

                string msg =
                    $"检测到多音字：\n\n" +
                    $"  原始识别：{origStr}\n" +
                    $"  建议修正：{corrStr}\n\n" +
                    $"是否采用建议读音？\n\n" +
                    $"「是」= 使用修正读音\n" +
                    $"「否」= 保持原始识别";

                int result = MessageBoxW(IntPtr.Zero, msg, "ZH to JA - 多音字确认",
                    0x4 | 0x20 | 0x40000);

                return result == 6;
            } catch (Exception e) {
                Log.Warning(e, "[ZH to JA] Failed to show polyphone dialog, using suggested reading.");
                return true;
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr h);

        [DllImport("user32.dll")]
        private static extern IntPtr GetProcessWindowStation();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
    }
}
