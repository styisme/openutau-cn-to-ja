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
// =====================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenUtau.Core;
using OpenUtau.Core.Editing;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Plugin.Builtin {

    /// <summary>两个入口共用的实现：算假名、拆音符、全部走 undo 命令。</summary>
    public abstract class Zh2JaKanaEditBase : BatchEdit {

        public abstract string Name { get; }

        /// <summary>true = 整条轨道（该轨道的所有片段）都转；false = 只转选中的音符。</summary>
        protected abstract bool WholeTrack { get; }

        public void Run(UProject project, UVoicePart part, List<UNote> selectedNotes, DocManager docManager) {
            if (project == null || part == null || docManager == null) return;

            // 一个轨道可能被切成好几个片段，整轨转换要把它们全都算进来
            var targets = new List<(UVoicePart part, UNote note)>();
            if (WholeTrack) {
                foreach (var voicePart in project.parts
                             .OfType<UVoicePart>()
                             .Where(p => p.trackNo == part.trackNo)
                             .OrderBy(p => p.position)) {
                    foreach (var note in voicePart.notes.OrderBy(n => n.position)) {
                        targets.Add((voicePart, note));
                    }
                }
            } else {
                foreach (var note in (selectedNotes ?? new List<UNote>()).OrderBy(n => n.position)) {
                    targets.Add((part, note));
                }
            }

            if (targets.Count == 0) {
                Log.Information("[ZH to JA] Kana conversion skipped: no notes.");
                return;
            }

            var notes = targets.Select(t => t.note).ToList();

            Zh2JaSettings settings;
            try {
                settings = LoadSettings(project, part);
            } catch (Exception e) {
                Log.Warning(e, "[ZH to JA] Failed to load zh2ja.yaml, using built-in defaults.");
                settings = Zh2JaSettings.CreateDefault();
            }

            var lyrics = notes.Select(n => n.lyric ?? string.Empty).ToList();
            // OpenUtau 把音素提示写在歌词里（"读[du]"），这类音符不动，尊重手填的音素
            var hasHint = notes.Select(n =>
                !string.IsNullOrEmpty(n.lyric) && n.lyric.Contains('[')).ToList();

            var results = Zh2JaKanaConverter.ConvertLines(lyrics, hasHint, settings);

            int changed = 0;   // 歌词被改写的音符数
            int added = 0;     // 拆出来的新音符数
            int skipped = 0;

            docManager.StartUndoGroup("command.batch.lyric", true);
            try {
                for (int i = 0; i < notes.Count; i++) {
                    var result = results[i];
                    if (result.Skip || result.Moras == null || result.Moras.Length == 0) {
                        skipped++;
                        continue;
                    }

                    var note = notes[i];
                    var ownerPart = targets[i].part;

                    // 只有一个假名：原地改歌词
                    if (result.Moras.Length == 1) {
                        string mora = result.Moras[0];
                        if (note.lyric != mora) {
                            docManager.ExecuteCmd(new ChangeNoteLyricCommand(ownerPart, note, mora));
                            changed++;
                        }
                        continue;
                    }

                    // 多个假名：第一个留在原音符，其余按拍长比例拆成新音符
                    int originalDuration = note.duration;
                    if (originalDuration <= 0) {
                        skipped++;
                        continue;
                    }

                    int[] durations = Zh2JaKanaConverter.SplitDurations(originalDuration, result.Moras.Length);

                    docManager.ExecuteCmd(new ChangeNoteLyricCommand(ownerPart, note, result.Moras[0]));
                    if (durations[0] != originalDuration) {
                        docManager.ExecuteCmd(new ResizeNoteCommand(ownerPart, note, durations[0] - originalDuration));
                    }

                    int position = note.position + durations[0];
                    for (int k = 1; k < result.Moras.Length; k++) {
                        var newNote = project.CreateNote(note.tone, position, durations[k]);
                        newNote.lyric = result.Moras[k];
                        docManager.ExecuteCmd(new AddNoteCommand(ownerPart, newNote));
                        position += durations[k];
                        added++;
                    }
                    changed++;
                }
            } finally {
                docManager.EndUndoGroup();
            }

            Log.Information(
                $"[ZH to JA] Kana conversion done ({Name}): " +
                $"{changed} lyrics changed, {added} notes added, {skipped} skipped.");
        }

        /// <summary>
        /// 配置来源与音素器一致：Plugins 目录的 zh2ja.yaml，再看音源目录里的 zh2ja.yaml。
        /// </summary>
        private static Zh2JaSettings LoadSettings(UProject project, UVoicePart part) {
            string pluginConfig = null;
            try {
                pluginConfig = Path.Combine(PathManager.Inst.PluginsPath, "zh2ja.yaml");
            } catch {
                // 没有 PathManager 时忽略
            }

            string singerConfig = null;
            try {
                if (part.trackNo >= 0 && part.trackNo < project.tracks.Count) {
                    var location = project.tracks[part.trackNo].Singer?.Location;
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
