// =====================================================================
// MyZHtoJAKanaEdit —— 在 OpenUtau 里把一条轨道的歌词一键转成日语谐音
//
// 入口：钢琴卷帘里右键音符 → 「外部」→
//         · ZH→JA 转谐音（整轨）
//         · ZH→JA 转谐音（选中）
//
// 做法：复用音素器同一套映射（Zh2JaKana + Zh2JaSettings）算出每个音符的假名，
// 一个音符只留一个假名，多出来的假名按拍长比例拆成新音符。
//
// 为什么是「外部」菜单而不是轨道头右键菜单：
//   OpenUtau 的轨道头右键菜单是写死在界面里的，插件没有往那里加菜单项的接口。
//   宿主唯一留给插件的编辑入口就是 ExternalBatchEdit（右键音符 → 外部）。
//   本文件只在支持该接口的 OpenUtau 里才会被加载，旧版本宿主会忽略它，
//   音素器（MyZHtoJAPlugin.dll）不受影响。
//
// 目标 API：OpenUtau 0.1.577.28 起的不可变 Doc 模型
//   BatchEdit.Run(ProjectDoc, Guid partId, IReadOnlyList<Guid> noteIds, DocManager)
//   + DocManager.ExecuteDocEdit / ProjectDocReducers.UpdateVoicePart
//   更老的宿主（BatchEdit.Run(UProject, UVoicePart, List<UNote>, ...)）加载本 DLL 时
//   会因接口签名不匹配被跳过，表现为「外部」菜单里没有这两项，音素器照常工作。
// =====================================================================

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Doc;
using OpenUtau.Core.Editing;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Plugin.Builtin {

    /// <summary>两个入口共用的实现：算假名、拆音符、整批走一次 Doc 编辑（一次撤销）。</summary>
    public abstract class Zh2JaKanaEditBase : BatchEdit {

        public abstract string Name { get; }

        /// <summary>true = 整条轨道（该轨道的所有片段）都转；false = 只转选中的音符。</summary>
        protected abstract bool WholeTrack { get; }

        public void Run(ProjectDoc doc, Guid partId, IReadOnlyList<Guid> selectedNoteIds, DocManager docManager) {
            if (doc == null || docManager == null) return;
            if (!doc.TryGetVoicePart(partId, out var clickedPart)) return;

            // ---------- 收集目标音符 ----------
            // 一条轨道可能被切成好几个片段，整轨转换要把它们全都算进来
            var targets = new List<(Guid partId, List<NoteDoc> notes)>();
            if (WholeTrack) {
                foreach (var voicePart in doc.Parts
                             .OfType<VoicePartDoc>()
                             .Where(p => p.TrackNo == clickedPart.TrackNo)
                             .OrderBy(p => p.Position)) {
                    var notes = voicePart.Notes.OrderBy(n => n.Position).ToList();
                    if (notes.Count > 0) targets.Add((voicePart.Id, notes));
                }
            } else {
                var notes = clickedPart.Notes.OrderBy(n => n.Position).ToList();
                // 没选中任何音符时（直接右键一个音符就点了菜单），退化为整片段
                if (selectedNoteIds != null && selectedNoteIds.Count > 0) {
                    var ids = new HashSet<Guid>(selectedNoteIds);
                    notes = notes.Where(n => ids.Contains(n.Id)).ToList();
                }
                if (notes.Count > 0) targets.Add((clickedPart.Id, notes));
            }

            if (targets.Count == 0) {
                Log.Information("[ZH to JA] Kana conversion skipped: no notes.");
                return;
            }

            Zh2JaSettings settings;
            try {
                settings = LoadSettings(doc, clickedPart.TrackNo);
            } catch (Exception e) {
                Log.Warning(e, "[ZH to JA] Failed to load zh2ja.yaml, using built-in defaults.");
                settings = Zh2JaSettings.CreateDefault();
            }

            // ---------- 算每个音符要放的假名 ----------
            var plans = new List<(Guid partId, Dictionary<Guid, string[]> edits)>();
            int changed = 0;   // 歌词被改写的音符数
            int added = 0;     // 拆出来的新音符数
            int skipped = 0;

            foreach (var (targetPartId, notes) in targets) {
                var lyrics = notes.Select(n => n.Lyric ?? string.Empty).ToList();
                // OpenUtau 把音素提示写在歌词里（"读[du]"），这类音符不动，尊重手填的音素
                var hasHint = notes
                    .Select(n => !string.IsNullOrEmpty(n.Lyric) && n.Lyric.Contains('['))
                    .ToList();

                var results = Zh2JaKanaConverter.ConvertLines(lyrics, hasHint, settings);
                var edits = new Dictionary<Guid, string[]>(notes.Count);

                for (int i = 0; i < notes.Count; i++) {
                    var result = results[i];
                    if (result.Skip || result.Moras == null || result.Moras.Length == 0) {
                        skipped++;
                        continue;
                    }
                    var note = notes[i];
                    edits[note.Id] = result.Moras;

                    if (result.Moras.Length == 1) {
                        if (note.Lyric != result.Moras[0]) changed++;
                    } else if (note.Duration > 0) {
                        changed++;
                        added += result.Moras.Length - 1;
                    }
                }

                if (edits.Count > 0) plans.Add((targetPartId, edits));
            }

            if (plans.Count == 0) {
                Log.Information($"[ZH to JA] Kana conversion done ({Name}): nothing to change, {skipped} skipped.");
                return;
            }

            // ---------- 一次性写回（一次撤销全部回退） ----------
            var validateOptions = WholeTrack
                ? new ValidateOptions { SkipTiming = true }
                : new ValidateOptions { SkipTiming = true, PartId = partId };

            bool committed = docManager.ExecuteDocEdit(current => {
                var result = current;
                foreach (var (targetPartId, edits) in plans) {
                    result = ProjectDocReducers.UpdateVoicePart(
                        result, targetPartId, vp => ApplyEdits(vp, edits));
                }
                return result;
            }, nameKey: "command.batch.lyric", validateOptions: validateOptions);

            Log.Information(
                $"[ZH to JA] Kana conversion done ({Name}): " +
                $"{changed} lyrics changed, {added} notes added, {skipped} skipped." +
                (committed ? string.Empty : " (no change committed)"));
        }

        /// <summary>
        /// 把算出来的假名写进片段：一个假名就原地改歌词，多个假名按拍长比例拆成新音符。
        /// 总时值保持不变。
        /// </summary>
        internal static VoicePartDoc ApplyEdits(VoicePartDoc part, Dictionary<Guid, string[]> edits) {
            var notes = new List<NoteDoc>(part.Notes.Length + edits.Count);

            foreach (var note in part.Notes) {
                if (!edits.TryGetValue(note.Id, out var moras) || moras == null || moras.Length == 0) {
                    notes.Add(note);
                    continue;
                }

                // 只有一个假名：原地改歌词
                if (moras.Length == 1) {
                    notes.Add(note.Lyric == moras[0] ? note : note with { Lyric = moras[0] });
                    continue;
                }

                // 多个假名：第一个留在原音符，其余按拍长比例拆成新音符
                if (note.Duration <= 0) {
                    notes.Add(note);
                    continue;
                }

                int[] durations = Zh2JaKanaConverter.SplitDurations(note.Duration, moras.Length);

                int position = note.Position;
                notes.Add(note with { Lyric = moras[0], Duration = durations[0] });
                position += durations[0];

                for (int k = 1; k < moras.Length; k++) {
                    notes.Add(NoteDoc.CreateDefault(note.Tone, position, durations[k], moras[k]));
                    position += durations[k];
                }
            }

            notes.Sort(CompareNotes);
            return part with { Notes = notes.ToImmutableArray() };
        }

        internal static int CompareNotes(NoteDoc a, NoteDoc b) {
            int byPosition = a.Position.CompareTo(b.Position);
            return byPosition != 0 ? byPosition : a.Duration.CompareTo(b.Duration);
        }

        /// <summary>
        /// 配置来源与音素器一致：Plugins 目录的 zh2ja.yaml，再看音源目录里的 zh2ja.yaml。
        /// </summary>
        private static Zh2JaSettings LoadSettings(ProjectDoc doc, int trackNo) {
            string pluginConfig = null;
            try {
                pluginConfig = Path.Combine(PathManager.Inst.PluginsPath, "zh2ja.yaml");
            } catch {
                // 没有 PathManager 时忽略
            }

            string singerConfig = null;
            try {
                string singerId = doc.GetTrackByNo(trackNo)?.SingerId;
                if (!string.IsNullOrEmpty(singerId)) {
                    string location = SingerManager.Inst.GetSinger(singerId)?.Location;
                    if (!string.IsNullOrEmpty(location)) {
                        singerConfig = Path.Combine(location, "zh2ja.yaml");
                    }
                }
            } catch {
                // 音源信息拿不到就不读音源目录的配置
            }

            return Zh2JaSettings.Load(pluginConfig, singerConfig);
        }
    }

    /// <summary>整条轨道一起转（最常用：右键该轨道里的任意一个音符）。</summary>
    public class Zh2JaKanaTrackEdit : Zh2JaKanaEditBase {
        public override string Name => "ZH→JA 转谐音（整轨）";
        protected override bool WholeTrack => true;
    }

    /// <summary>只转选中的音符。</summary>
    public class Zh2JaKanaSelectionEdit : Zh2JaKanaEditBase {
        public override string Name => "ZH→JA 转谐音（选中）";
        protected override bool WholeTrack => false;
    }
}
