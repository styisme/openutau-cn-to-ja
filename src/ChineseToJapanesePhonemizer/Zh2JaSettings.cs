// =====================================================================
// Zh2JaSettings —— 配置模型 + 运行期配置容器
//
// 音素器（渲染时）和“转谐音”功能（编辑时）共用这一份配置加载逻辑，
// 保证两边算出来的假名完全一致。
//
// 配置来源（后者覆盖前者）：
//   1. 代码内置默认表（Zh2JaCore.DefaultFullPinyinMap / DefaultPolyphoneMap）
//   2. <OpenUtau>/Plugins/zh2ja.yaml
//   3. <音源目录>/zh2ja.yaml
// =====================================================================

using System;
using System.Collections.Generic;
using System.IO;
using OpenUtau.Core;
using Serilog;
using YamlDotNet.Serialization;

namespace OpenUtau.Plugin.Builtin {

    // =================================================================
    // YAML 配置结构
    // =================================================================
    public class Zh2JaConfig {
        [YamlMember(Alias = "full_pinyin")]
        public Dictionary<string, List<string>> FullPinyin { get; set; } = new();

        [YamlMember(Alias = "polyphones")]
        public Dictionary<string, string> Polyphones { get; set; } = new();

        [YamlMember(Alias = "alias_overrides")]
        public Dictionary<string, List<string>> AliasOverrides { get; set; } = new();

        [YamlMember(Alias = "ask_polyphone")]
        public bool AskPolyphone { get; set; } = false;

        [YamlMember(Alias = "polyphone_decisions")]
        public Dictionary<string, bool> PolyphoneDecisions { get; set; } = new();

        [YamlMember(Alias = "disable_tone3")]
        public bool DisableTone3 { get; set; } = false;

        [YamlMember(Alias = "disable_light_tone")]
        public bool DisableLightTone { get; set; } = false;

        [YamlMember(Alias = "disable_tone_timing")]
        public bool DisableToneTiming { get; set; } = false;

        [YamlMember(Alias = "disable_double_char")]
        public bool DisableDoubleChar { get; set; } = false;

        [YamlMember(Alias = "disable_vcv")]
        public bool DisableVcv { get; set; } = false;

        // 鼻音韵尾处理模式：
        //   none  → 完全省略「ん」
        //   short → 「ん」只占音符末尾 nasal_ms 毫秒（默认，推荐）
        //   full  → 保留完整采样
        [YamlMember(Alias = "nasal_mode")]
        public string NasalMode { get; set; } = "short";

        // short 模式下「ん」占音符末尾的毫秒数（有下一个音符时会自动 ×1.5）
        [YamlMember(Alias = "nasal_ms")]
        public int NasalMs { get; set; } = 120;

        // 是否启用通配符 * 过渡音素（对 Defoko 等 CV 音源有效）
        [YamlMember(Alias = "use_wildcard")]
        public bool UseWildcard { get; set; } = true;

        // 音源别名是纯罗马音（ka / a k a）时，自动把假名别名降级成罗马音再匹配。
        // 默认开启；假名音源不会因此受影响（假名先命中就返回）。
        [YamlMember(Alias = "romaji_fallback")]
        public bool RomajiFallback { get; set; } = true;
    }

    // =================================================================
    // 运行期配置
    // =================================================================
    public class Zh2JaSettings {

        public Dictionary<string, string[]> FullPinyin { get; } = new();
        public Dictionary<string, string> Polyphones { get; } = new();
        public Dictionary<string, List<string>> AliasOverrides { get; } = new();
        public Dictionary<string, bool> PolyphoneDecisions { get; } = new();

        public List<string> LoadedFrom { get; } = new();

        public bool AskPolyphone { get; set; } = false;
        public bool DisableTone3 { get; set; } = false;
        public bool DisableLightTone { get; set; } = false;
        public bool DisableToneTiming { get; set; } = false;
        public bool DisableDoubleChar { get; set; } = false;
        public bool DisableVcv { get; set; } = false;
        public string NasalMode { get; set; } = "short";
        public int NasalMs { get; set; } = 120;
        public bool UseWildcard { get; set; } = true;
        public bool RomajiFallback { get; set; } = true;

        /// <summary>内置默认表，未读到任何 YAML 时也能工作。</summary>
        public static Zh2JaSettings CreateDefault() {
            var settings = new Zh2JaSettings();
            foreach (var kv in Zh2JaCore.DefaultFullPinyinMap) {
                settings.FullPinyin[kv.Key] = kv.Value;
            }
            foreach (var kv in Zh2JaCore.DefaultPolyphoneMap) {
                settings.Polyphones[kv.Key] = kv.Value;
            }
            return settings;
        }

        /// <summary>
        /// 建一份内置默认值，并按顺序叠加若干 YAML（不存在 / 解析失败的路径自动跳过，
        /// 空字符串和 null 也直接跳过）。
        /// </summary>
        public static Zh2JaSettings Load(params string[] paths) {
            var settings = CreateDefault();
            if (paths == null) return settings;
            foreach (var path in paths) {
                settings.ApplyFile(path);
            }
            return settings;
        }

        /// <summary>读取一个 YAML 到当前配置，返回是否真的读到了。</summary>
        public bool ApplyFile(string path) {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return false;
            try {
                var text = File.ReadAllText(path);
                var cfg = Core.Yaml.DefaultDeserializer.Deserialize<Zh2JaConfig>(text);
                if (cfg == null) return false;
                Apply(cfg);
                LoadedFrom.Add(path);
                Log.Information(
                    $"[ZH to JA] Loaded config from {path} " +
                    $"(nasal_mode={NasalMode}, nasal_ms={NasalMs}, use_wildcard={UseWildcard})");
                return true;
            } catch (Exception e) {
                Log.Error(e, $"Failed to load zh2ja config: {path}");
                return false;
            }
        }

        /// <summary>把一份 YAML 模型叠加到当前配置上（后读到的覆盖先读到的）。</summary>
        public void Apply(Zh2JaConfig cfg) {
            if (cfg == null) return;

            if (cfg.FullPinyin != null) {
                foreach (var kv in cfg.FullPinyin) {
                    if (kv.Value != null) FullPinyin[kv.Key] = kv.Value.ToArray();
                }
            }
            if (cfg.Polyphones != null) {
                foreach (var kv in cfg.Polyphones) Polyphones[kv.Key] = kv.Value;
            }
            if (cfg.AliasOverrides != null) {
                foreach (var kv in cfg.AliasOverrides) {
                    if (kv.Value != null) AliasOverrides[kv.Key] = kv.Value;
                }
            }
            if (cfg.PolyphoneDecisions != null) {
                foreach (var kv in cfg.PolyphoneDecisions) PolyphoneDecisions[kv.Key] = kv.Value;
            }

            AskPolyphone = cfg.AskPolyphone;
            DisableTone3 = cfg.DisableTone3;
            DisableLightTone = cfg.DisableLightTone;
            DisableToneTiming = cfg.DisableToneTiming;
            DisableDoubleChar = cfg.DisableDoubleChar;
            DisableVcv = cfg.DisableVcv;
            NasalMode = cfg.NasalMode ?? "short";
            NasalMs = cfg.NasalMs;
            if (NasalMs < 30) NasalMs = 30;
            if (NasalMs > 500) NasalMs = 500;
            UseWildcard = cfg.UseWildcard;
            RomajiFallback = cfg.RomajiFallback;
        }
    }
}
