// =====================================================================
// Zh2JaKana —— “中文歌词 → 日语谐音（假名）”的纯计算核心
//
// 这个文件只做一件事：给定一串音符歌词，算出每个音符应该显示成什么假名，
// 并且一个音符最多只放一个假名（モーラ）。多出来的假名由调用方拆成新音符。
//
// 它和音素器走同一套映射（Zh2JaCore + Zh2JaSettings），所以“把歌词转成假名”
// 之后再交给日语音素器渲染，唱出来和原来用中文歌词渲染是同一个读音。
// =====================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using OpenUtau.Core;

namespace OpenUtau.Plugin.Builtin {

    /// <summary>一个音符的转换结果。</summary>
    public sealed class KanaNoteResult {
        /// <summary>true = 这条音符不动（伴奏标记、已转好、有音素提示、空歌词……）。</summary>
        public bool Skip;

        /// <summary>
        /// 这个音符要拆成的假名，一个元素对应一个音符。
        /// 只有一个元素时表示原地改歌词；空字符串表示清空歌词（原来的纯标点音符）。
        /// </summary>
        public string[] Moras = Array.Empty<string>();

        public override string ToString() => Skip ? "<skip>" : string.Join("|", Moras);
    }

    public static class Zh2JaKanaConverter {

        /// <summary>菜单/文档里共用的功能名。</summary>
        public const string FeatureName = "转换为谐音（假名）";

        /// <summary>最多往下看几个字的上下文来判多音字（与音素器一致）。</summary>
        private const int MaxPolyphoneWindow = 4;

        /// <summary>
        /// 批量转换。
        /// </summary>
        /// <param name="lyrics">每个音符的歌词，按时间顺序排列。</param>
        /// <param name="hasPhoneticHint">对应音符是否已有音素提示（有则跳过，尊重用户手填的音素）。</param>
        /// <param name="settings">配置（拼音表 / 多音字 / 是否询问……）。</param>
        public static List<KanaNoteResult> ConvertLines(
            IReadOnlyList<string> lyrics,
            IReadOnlyList<bool> hasPhoneticHint,
            Zh2JaSettings settings) {

            if (lyrics == null) return new List<KanaNoteResult>();
            settings ??= Zh2JaSettings.CreateDefault();

            int count = lyrics.Count;
            var results = new List<KanaNoteResult>(count);
            for (int i = 0; i < count; i++) results.Add(new KanaNoteResult());

            // ---------- 第一步：预处理每个音符，并拆成音节 ----------
            var noteSyllables = new List<string>[count];
            var clearLyric = new bool[count];
            var flatSyllables = new List<string>();
            var flatOwner = new List<int>();

            for (int i = 0; i < count; i++) {
                if (hasPhoneticHint != null && i < hasPhoneticHint.Count && hasPhoneticHint[i]) {
                    results[i].Skip = true;
                    continue;
                }

                string prepared = Preprocess(lyrics[i], out bool blank, out bool punctuationOnly);
                if (blank) {
                    results[i].Skip = true;
                    continue;
                }
                if (punctuationOnly) {
                    clearLyric[i] = true;
                    continue;
                }

                var syllables = SplitSyllables(prepared);
                if (syllables.Count == 0) {
                    clearLyric[i] = true;
                    continue;
                }

                noteSyllables[i] = syllables;
                foreach (var syllable in syllables) {
                    flatSyllables.Add(syllable);
                    flatOwner.Add(i);
                }
            }

            // ---------- 第二步：汉字 → 拼音 ----------
            var pinyin = flatSyllables.Count > 0
                ? BaseChinesePhonemizer.Romanize(flatSyllables).ToList()
                : new List<string>();

            // ---------- 第三步：多音字上下文修正 ----------
            ApplyPolyphones(pinyin, settings);

            // ---------- 第四步：拼音 → 假名（モーラ） ----------
            var noteMoras = new List<string>[count];
            for (int i = 0; i < count; i++) noteMoras[i] = new List<string>();

            for (int k = 0; k < pinyin.Count; k++) {
                noteMoras[flatOwner[k]].AddRange(MorasFor(pinyin[k], settings));
            }

            for (int i = 0; i < count; i++) {
                if (results[i].Skip) continue;
                if (clearLyric[i]) {
                    results[i].Moras = new[] { "" };
                    continue;
                }
                var moras = noteMoras[i];
                if (moras.Count == 0) {
                    results[i].Skip = true;
                    continue;
                }
                results[i].Moras = moras.ToArray();
            }

            return results;
        }

        /// <summary>
        /// 把一个音符的时值按假名个数切开；保证每个音符至少 1 tick，
        /// 余数从前面的音符开始分配，总时值不变。
        /// </summary>
        public static int[] SplitDurations(int totalTicks, int moraCount) {
            if (moraCount <= 0) return Array.Empty<int>();
            if (moraCount == 1) return new[] { Math.Max(1, totalTicks) };
            if (totalTicks <= 0) return Enumerable.Repeat(1, moraCount).ToArray();
            if (totalTicks < moraCount) return Enumerable.Repeat(1, moraCount).ToArray();

            int per = totalTicks / moraCount;
            int remainder = totalTicks % moraCount;
            var result = new int[moraCount];
            for (int i = 0; i < moraCount; i++) {
                result[i] = per + (i < remainder ? 1 : 0);
            }
            return result;
        }

        /// <summary>歌词里已经有假名（说明已经转过了）。</summary>
        public static bool IsAlreadyKana(string lyric) =>
            !string.IsNullOrEmpty(lyric) && Zh2JaCore.ContainsJapaneseKana(lyric);

        // -----------------------------------------------------------------
        // 内部实现
        // -----------------------------------------------------------------

        /// <summary>
        /// 标点 → 空格、声调数字 → 音高、阿拉伯数字 → 拼音、长音符号去掉。
        /// blank = 本来就是空歌词或伴奏标记；punctuationOnly = 处理完只剩空。
        /// </summary>
        private static string Preprocess(string lyric, out bool blank, out bool punctuationOnly) {
            blank = false;
            punctuationOnly = false;

            if (string.IsNullOrWhiteSpace(lyric)) {
                blank = true;
                return string.Empty;
            }

            string trimmed = lyric.Trim();
            if (trimmed == "-" || trimmed == "R" || trimmed == "+") {
                blank = true;
                return string.Empty;
            }

            // 已经是假名 ⇒ 不再动它，避免二次转换
            if (Zh2JaCore.ContainsJapaneseKana(trimmed)) {
                blank = true;
                return string.Empty;
            }

            string text = Zh2JaCore.ReplacePunctuation(trimmed);
            var (baseLyric, _) = Zh2JaCore.ParseToneMarks(text);
            text = baseLyric ?? string.Empty;
            text = Zh2JaCore.ReplaceDigits(text);
            text = Zh2JaCore.StripLongMarks(text).Trim();

            if (text.Length == 0) {
                punctuationOnly = true;
                return string.Empty;
            }
            return text;
        }

        /// <summary>
        /// 一个音符里可能塞了多个音节（"你好" 或 "ni hao"），先拆开：
        /// 汉字逐字拆，显式分隔符切开，英文/其它整词保留。
        /// </summary>
        private static List<string> SplitSyllables(string text) {
            var result = new List<string>();
            var tokens = text.Split(
                new[] { ' ', ',', '，', '、', '/', '|', '\t' },
                StringSplitOptions.RemoveEmptyEntries);

            foreach (var token in tokens) {
                if (token.Length == 1) {
                    result.Add(token);
                    continue;
                }
                if (IsAllHanzi(token)) {
                    foreach (char c in token) result.Add(c.ToString());
                    continue;
                }
                result.Add(token);
            }
            return result;
        }

        private static bool IsAllHanzi(string text) {
            foreach (char c in text) {
                if (!IsHanzi(c)) return false;
            }
            return text.Length > 0;
        }

        private static bool IsHanzi(char c) {
            return (c >= 0x4E00 && c <= 0x9FFF)     // 基本区
                || (c >= 0x3400 && c <= 0x4DBF)     // 扩展 A
                || (c >= 0xF900 && c <= 0xFAFF);    // 兼容区
        }

        /// <summary>
        /// 与音素器 FixPolyphones 相同的 n-gram 逻辑：先查缓存过的决定，
        /// 配置了 ask_polyphone 才弹框，否则默认采用建议读音。
        /// </summary>
        private static void ApplyPolyphones(List<string> pinyin, Zh2JaSettings settings) {
            if (pinyin.Count < 2) return;

            for (int i = 0; i < pinyin.Count; i++) {
                for (int len = Math.Min(MaxPolyphoneWindow, pinyin.Count - i); len >= 2; len--) {
                    string pattern = string.Join(" ", pinyin.Skip(i).Take(len));
                    if (!settings.Polyphones.TryGetValue(pattern, out var replacement)) continue;

                    var parts = replacement.Split(' ');
                    if (parts.Length != len) break;

                    bool useCorrection;
                    if (settings.PolyphoneDecisions.TryGetValue(pattern, out bool cached)) {
                        useCorrection = cached;
                    } else if (settings.AskPolyphone) {
                        useCorrection = Zh2JaUi.ConfirmPolyphone(
                            pattern,
                            pinyin.Skip(i).Take(len).ToArray(),
                            parts);
                        settings.PolyphoneDecisions[pattern] = useCorrection;
                    } else {
                        settings.PolyphoneDecisions[pattern] = true;
                        useCorrection = true;
                    }

                    if (!useCorrection) continue;

                    for (int j = 0; j < len; j++) {
                        pinyin[i + j] = parts[j];
                    }
                    i += len - 1;
                    break;
                }
            }
        }

        /// <summary>一个拼音音节的假名；不是拼音就原样返回一个单元。</summary>
        private static List<string> MorasFor(string pinyin, Zh2JaSettings settings) {
            var moras = new List<string>();
            if (string.IsNullOrWhiteSpace(pinyin)) return moras;

            var parsed = Zh2JaCore.ParsePinyin(pinyin);
            if (parsed == null) {
                moras.Add(pinyin.Trim());
                return moras;
            }

            string[] cc = parsed.Length > 1
                ? parsed.Take(parsed.Length - 1).ToArray()
                : Array.Empty<string>();
            string final = parsed[parsed.Length - 1];

            moras = Zh2JaCore.GenerateMoras(cc, final, settings.FullPinyin);
            if (moras.Count == 0) moras.Add(pinyin.Trim());
            return moras;
        }
    }
}
