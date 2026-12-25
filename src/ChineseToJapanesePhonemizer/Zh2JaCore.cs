// =====================================================================
// Zh2JaCore - 纯逻辑与数据表
// 从 ChineseToJapanesePhonemizer 抽出，不依赖 OpenUtau 运行时。
//
// v2.2.2 修复：LightToneChars 移除感叹词，修复「哦」无声
// v2.3.0 新增：数字读法扩展（日期/时间/小数/百分比/千位逗号）
// =====================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenUtau.Plugin.Builtin {

    internal static class Zh2JaCore {

        // ------------------------------------------------------------
        // 数字读法：日期 / 时间识别正则
        // ------------------------------------------------------------
        private static readonly Regex DateRegex = new Regex(
            @"\d{4}[-/]\d{1,2}[-/]\d{1,2}", RegexOptions.Compiled);
        private static readonly Regex TimeRegex = new Regex(
            @"\d{1,2}:\d{2}(?::\d{2})?", RegexOptions.Compiled);

        // ------------------------------------------------------------
        // 数据表
        // ------------------------------------------------------------
        internal static readonly Dictionary<string, string> RomajiToKana = new() {
            { "a", "あ" }, { "i", "い" }, { "u", "う" }, { "e", "え" }, { "o", "お" },
            { "n", "ん" }, { "N", "ん" },
            { "ba", "ば" }, { "bi", "び" }, { "bu", "ぶ" }, { "be", "べ" }, { "bo", "ぼ" },
            { "bya", "びゃ" }, { "byu", "びゅ" }, { "byo", "びょ" },
            { "pa", "ぱ" }, { "pi", "ぴ" }, { "pu", "ぷ" }, { "pe", "ぺ" }, { "po", "ぽ" },
            { "pya", "ぴゃ" }, { "pyu", "ぴゅ" }, { "pyo", "ぴょ" },
            { "ma", "ま" }, { "mi", "み" }, { "mu", "む" }, { "me", "め" }, { "mo", "も" },
            { "mya", "みゃ" }, { "myu", "みゅ" }, { "myo", "みょ" },
            { "fa", "ふぁ" }, { "fi", "ふぃ" }, { "fu", "ふ" }, { "fe", "ふぇ" }, { "fo", "ふぉ" },
            { "ha", "は" }, { "hi", "ひ" }, { "hu", "ふ" }, { "he", "へ" }, { "ho", "ほ" },
            { "hya", "ひゃ" }, { "hyu", "ひゅ" }, { "hyo", "ひょ" },
            { "da", "だ" }, { "di", "でぃ" }, { "du", "どぅ" }, { "de", "で" }, { "do", "ど" },
            { "dya", "じゃ" }, { "dyu", "じゅ" }, { "dyo", "じょ" },
            { "ta", "た" }, { "ti", "てぃ" }, { "tu", "とぅ" }, { "te", "て" }, { "to", "と" },
            { "tya", "ちゃ" }, { "tyu", "ちゅ" }, { "tyo", "ちょ" },
            { "na", "な" }, { "ni", "に" }, { "nu", "ぬ" }, { "ne", "ね" }, { "no", "の" },
            { "nya", "にゃ" }, { "nyu", "にゅ" }, { "nyo", "にょ" },
            { "ra", "ら" }, { "ri", "り" }, { "ru", "る" }, { "re", "れ" }, { "ro", "ろ" },
            { "rya", "りゃ" }, { "ryu", "りゅ" }, { "ryo", "りょ" },
            { "ga", "が" }, { "gi", "ぎ" }, { "gu", "ぐ" }, { "ge", "げ" }, { "go", "ご" },
            { "gya", "ぎゃ" }, { "gyu", "ぎゅ" }, { "gyo", "ぎょ" },
            { "ka", "か" }, { "ki", "き" }, { "ku", "く" }, { "ke", "け" }, { "ko", "こ" },
            { "kya", "きゃ" }, { "kyu", "きゅ" }, { "kyo", "きょ" },
            { "za", "ざ" }, { "zi", "じ" }, { "zu", "ず" }, { "ze", "ぜ" }, { "zo", "ぞ" },
            { "ja", "じゃ" }, { "ji", "じ" }, { "ju", "じゅ" }, { "je", "じぇ" }, { "jo", "じょ" },
            { "sa", "さ" }, { "si", "す" }, { "su", "す" }, { "se", "せ" }, { "so", "そ" },
            { "sha", "しゃ" }, { "shi", "し" }, { "shu", "しゅ" }, { "she", "しぇ" }, { "sho", "しょ" },
            { "tsa", "つぁ" }, { "tsi", "つぃ" }, { "tsu", "つ" }, { "tse", "つぇ" }, { "tso", "つぉ" },
            { "cha", "ちゃ" }, { "chi", "ち" }, { "chu", "ちゅ" }, { "che", "ちぇ" }, { "cho", "ちょ" },
            { "ya", "や" }, { "yu", "ゆ" }, { "ye", "いぇ" }, { "yo", "よ" },
            { "wa", "わ" }, { "wi", "うぃ" }, { "wu", "う" }, { "we", "うぇ" }, { "wo", "うぉ" },
            { "va", "ヴぁ" }, { "vi", "ヴぃ" }, { "vu", "ヴ" }, { "ve", "ヴぇ" }, { "vo", "ヴぉ" },
        };

        internal static readonly string[] Initials = {
            "zh", "ch", "sh",
            "b", "p", "m", "f", "d", "t", "n", "l",
            "g", "k", "h", "j", "q", "x", "r", "z", "c", "s",
            "y", "w"
        };

        internal static readonly string[] Finals = {
            "iang", "iong", "uang", "ueng",
            "ang", "eng", "ing", "ong", "ian", "iao", "uan", "uai", "van",
            "ai", "ei", "ao", "ou", "an", "en", "in", "un", "er",
            "ia", "ie", "iu", "ua", "uo", "ui", "ue", "ve", "vn",
            "a", "o", "e", "i", "u", "v"
        };

        internal static readonly Dictionary<string, string> InitialMap = new() {
            { "b", "b" }, { "p", "p" }, { "m", "m" }, { "f", "h" },
            { "d", "d" }, { "t", "t" }, { "n", "n" }, { "l", "r" },
            { "g", "g" }, { "k", "k" }, { "h", "h" },
            { "j", "j" }, { "q", "ch" }, { "x", "sh" },
            { "zh", "j" }, { "ch", "ch" }, { "sh", "sh" }, { "r", "r" },
            { "z", "z" }, { "c", "ts" }, { "s", "s" },
            { "y", "y" }, { "w", "w" }
        };

        // 仅保留真正的语法助词（无声调、应轻声化）
        internal static readonly HashSet<string> LightToneChars = new() {
            "的", "了", "着", "呢", "吧", "吗",
        };

        internal static readonly Dictionary<string, string[]> DefaultFullPinyinMap = new() {
            { "a",   new[]{"a"} },        { "ai",  new[]{"a", "i"} },
            { "an",  new[]{"a", "n"} },   { "ang", new[]{"a", "n"} },
            { "ao",  new[]{"a", "o"} },   { "o",   new[]{"o"} },
            { "ou",  new[]{"o", "o"} },   { "e",   new[]{"e"} },
            { "en",  new[]{"e", "n"} },   { "eng", new[]{"e", "n"} },
            { "er",  new[]{"a"} },        { "i",   new[]{"i"} },
            { "u",   new[]{"u"} },        { "v",   new[]{"yu"} },
            { "ba",   new[]{"ba"} },          { "bo",   new[]{"bo"} },
            { "bai",  new[]{"ba", "i"} },     { "bei",  new[]{"be", "i"} },
            { "bao",  new[]{"ba", "o"} },     { "ban",  new[]{"ba", "n"} },
            { "ben",  new[]{"be", "n"} },     { "bang", new[]{"ba", "n"} },
            { "beng", new[]{"be", "n"} },     { "bi",   new[]{"bi"} },
            { "bie",  new[]{"bi", "e"} },     { "biao", new[]{"bya", "o"} },
            { "bian", new[]{"bya", "n"} },    { "bin",  new[]{"bi", "n"} },
            { "bing", new[]{"bi", "n"} },     { "bu",   new[]{"bu"} },
            { "pa",   new[]{"pa"} },          { "po",   new[]{"po"} },
            { "pai",  new[]{"pa", "i"} },     { "pei",  new[]{"pe", "i"} },
            { "pao",  new[]{"pa", "o"} },     { "pou",  new[]{"po", "o"} },
            { "pan",  new[]{"pa", "n"} },     { "pen",  new[]{"pe", "n"} },
            { "pang", new[]{"pa", "n"} },     { "peng", new[]{"pe", "n"} },
            { "pi",   new[]{"pi"} },          { "pie",  new[]{"pi", "e"} },
            { "piao", new[]{"pya", "o"} },    { "pian", new[]{"pya", "n"} },
            { "pin",  new[]{"pi", "n"} },     { "ping", new[]{"pi", "n"} },
            { "pu",   new[]{"pu"} },
            { "ma",   new[]{"ma"} },          { "mo",   new[]{"mo"} },
            { "me",   new[]{"me"} },          { "mai",  new[]{"ma", "i"} },
            { "mei",  new[]{"me", "i"} },     { "mao",  new[]{"ma", "o"} },
            { "mou",  new[]{"mo", "o"} },     { "man",  new[]{"ma", "n"} },
            { "men",  new[]{"me", "n"} },     { "mang", new[]{"ma", "n"} },
            { "meng", new[]{"me", "n"} },     { "mi",   new[]{"mi"} },
            { "mie",  new[]{"mi", "e"} },     { "miao", new[]{"mya", "o"} },
            { "miu",  new[]{"myu"} },         { "mian", new[]{"mya", "n"} },
            { "min",  new[]{"mi", "n"} },     { "ming", new[]{"mi", "n"} },
            { "mu",   new[]{"mu"} },
            { "fa",   new[]{"fa"} },          { "fo",   new[]{"fo"} },
            { "fei",  new[]{"fe", "i"} },     { "fou",  new[]{"fo", "o"} },
            { "fan",  new[]{"fa", "n"} },     { "fen",  new[]{"fe", "n"} },
            { "fang", new[]{"fa", "n"} },     { "feng", new[]{"fe", "n"} },
            { "fu",   new[]{"fu"} },
            { "da",   new[]{"da"} },          { "de",   new[]{"de"} },
            { "dai",  new[]{"da", "i"} },     { "dei",  new[]{"de", "i"} },
            { "dao",  new[]{"da", "o"} },     { "dou",  new[]{"do", "o"} },
            { "dan",  new[]{"da", "n"} },     { "den",  new[]{"de", "n"} },
            { "dang", new[]{"da", "n"} },     { "deng", new[]{"de", "n"} },
            { "di",   new[]{"di"} },          { "dia",  new[]{"ja"} },
            { "die",  new[]{"di", "e"} },     { "diao", new[]{"dya", "o"} },
            { "diu",  new[]{"ju"} },          { "dian", new[]{"dya", "n"} },
            { "ding", new[]{"di", "n"} },     { "dong", new[]{"do", "n"} },
            { "du",   new[]{"du"} },          { "duo",  new[]{"du", "o"} },
            { "dui",  new[]{"du", "i"} },     { "duan", new[]{"du", "a", "n"} },
            { "dun",  new[]{"du", "n"} },
            { "ta",   new[]{"ta"} },          { "te",   new[]{"te"} },
            { "tai",  new[]{"ta", "i"} },     { "tao",  new[]{"ta", "o"} },
            { "tou",  new[]{"to", "o"} },     { "tan",  new[]{"ta", "n"} },
            { "tang", new[]{"ta", "n"} },     { "teng", new[]{"te", "n"} },
            { "ti",   new[]{"ti"} },          { "tie",  new[]{"ti", "e"} },
            { "tiao", new[]{"tya", "o"} },    { "tian", new[]{"tya", "n"} },
            { "ting", new[]{"ti", "n"} },     { "tong", new[]{"to", "n"} },
            { "tu",   new[]{"tu"} },          { "tuo",  new[]{"tu", "o"} },
            { "tui",  new[]{"tu", "i"} },     { "tuan", new[]{"tu", "a", "n"} },
            { "tun",  new[]{"tu", "n"} },
            { "na",   new[]{"na"} },          { "ne",   new[]{"ne"} },
            { "nai",  new[]{"na", "i"} },     { "nei",  new[]{"ne", "i"} },
            { "nao",  new[]{"na", "o"} },     { "nou",  new[]{"no", "o"} },
            { "nan",  new[]{"na", "n"} },     { "nen",  new[]{"ne", "n"} },
            { "nang", new[]{"na", "n"} },     { "neng", new[]{"ne", "n"} },
            { "ni",   new[]{"ni"} },          { "nie",  new[]{"ni", "e"} },
            { "niao", new[]{"nya", "o"} },    { "niu",  new[]{"nyu"} },
            { "nian", new[]{"nya", "n"} },    { "nin",  new[]{"ni", "n"} },
            { "niang",new[]{"nya", "n"} },    { "ning", new[]{"ni", "n"} },
            { "nong", new[]{"no", "n"} },     { "nu",   new[]{"nu"} },
            { "nuo",  new[]{"nu", "o"} },     { "nuan", new[]{"nu", "a", "n"} },
            { "nv",   new[]{"nyu"} },         { "nve",  new[]{"nyu", "e"} },
            { "la",   new[]{"ra"} },          { "le",   new[]{"re"} },
            { "lai",  new[]{"ra", "i"} },     { "lei",  new[]{"re", "i"} },
            { "lao",  new[]{"ra", "o"} },     { "lou",  new[]{"ro", "o"} },
            { "lan",  new[]{"ra", "n"} },     { "lang", new[]{"ra", "n"} },
            { "leng", new[]{"re", "n"} },     { "li",   new[]{"ri"} },
            { "lia",  new[]{"rya"} },         { "lie",  new[]{"ri", "e"} },
            { "liao", new[]{"rya", "o"} },    { "liu",  new[]{"ryu"} },
            { "lian", new[]{"rya", "n"} },    { "lin",  new[]{"ri", "n"} },
            { "liang",new[]{"rya", "n"} },    { "ling", new[]{"ri", "n"} },
            { "long", new[]{"ro", "n"} },     { "lu",   new[]{"ru"} },
            { "luo",  new[]{"ru", "o"} },     { "luan", new[]{"ru", "a", "n"} },
            { "lun",  new[]{"ru", "n"} },     { "lv",   new[]{"ryu"} },
            { "lve",  new[]{"ryu", "e"} },
            { "ga",   new[]{"ga"} },          { "ge",   new[]{"ge"} },
            { "gai",  new[]{"ga", "i"} },     { "gei",  new[]{"ge", "i"} },
            { "gao",  new[]{"ga", "o"} },     { "gou",  new[]{"go", "o"} },
            { "gan",  new[]{"ga", "n"} },     { "gen",  new[]{"ge", "n"} },
            { "gang", new[]{"ga", "n"} },     { "geng", new[]{"ge", "n"} },
            { "gong", new[]{"go", "n"} },     { "gu",   new[]{"gu"} },
            { "gua",  new[]{"gu", "a"} },     { "guo",  new[]{"gu", "o"} },
            { "guai", new[]{"gu", "a", "i"} },{ "gui",  new[]{"gu", "i"} },
            { "guan", new[]{"gu", "a", "n"} },{ "guang",new[]{"gu", "a", "n"} },
            { "gun",  new[]{"gu", "n"} },
            { "ka",   new[]{"ka"} },          { "ke",   new[]{"ke"} },
            { "kai",  new[]{"ka", "i"} },     { "kei",  new[]{"ke", "i"} },
            { "kao",  new[]{"ka", "o"} },     { "kou",  new[]{"ko", "o"} },
            { "kan",  new[]{"ka", "n"} },     { "ken",  new[]{"ke", "n"} },
            { "kang", new[]{"ka", "n"} },     { "keng", new[]{"ke", "n"} },
            { "kong", new[]{"ko", "n"} },     { "ku",   new[]{"ku"} },
            { "kua",  new[]{"ku", "a"} },     { "kuo",  new[]{"ku", "o"} },
            { "kuai", new[]{"ku", "a", "i"} },{ "kui",  new[]{"ku", "i"} },
            { "kuan", new[]{"ku", "a", "n"} },{ "kuang",new[]{"ku", "a", "n"} },
            { "kun",  new[]{"ku", "n"} },
            { "ha",   new[]{"ha"} },          { "he",   new[]{"he"} },
            { "hai",  new[]{"ha", "i"} },     { "hei",  new[]{"he", "i"} },
            { "hao",  new[]{"ha", "o"} },     { "hou",  new[]{"ho", "o"} },
            { "han",  new[]{"ha", "n"} },     { "hen",  new[]{"he", "n"} },
            { "hang", new[]{"ha", "n"} },     { "heng", new[]{"he", "n"} },
            { "hong", new[]{"ho", "n"} },     { "hu",   new[]{"fu"} },
            { "hua",  new[]{"fa"} },          { "huo",  new[]{"fu", "o"} },
            { "huai", new[]{"fa", "i"} },     { "hui",  new[]{"fu", "i"} },
            { "huan", new[]{"fa", "n"} },     { "huang",new[]{"fa", "n"} },
            { "hun",  new[]{"fu", "n"} },
            { "ji",   new[]{"ji"} },          { "jia",  new[]{"ja"} },
            { "jie",  new[]{"je"} },          { "jiao", new[]{"ja", "o"} },
            { "jiu",  new[]{"ju"} },          { "jian", new[]{"je", "n"} },
            { "jin",  new[]{"ji", "n"} },     { "jiang",new[]{"ja", "n"} },
            { "jing", new[]{"ji", "n"} },     { "jiong",new[]{"jo", "n"} },
            { "ju",   new[]{"ju"} },          { "jue",  new[]{"ju", "e"} },
            { "juan", new[]{"ju", "e", "n"} },{ "jun",  new[]{"ju", "n"} },
            { "qi",   new[]{"chi"} },         { "qia",  new[]{"cha"} },
            { "qie",  new[]{"che"} },         { "qiao", new[]{"cha", "o"} },
            { "qiu",  new[]{"chu"} },         { "qian", new[]{"che", "n"} },
            { "qin",  new[]{"chi", "n"} },    { "qiang",new[]{"cha", "n"} },
            { "qing", new[]{"chi", "n"} },    { "qiong",new[]{"cho", "n"} },
            { "qu",   new[]{"chu"} },         { "que",  new[]{"chu", "e"} },
            { "quan", new[]{"chu", "e", "n"} },{ "qun", new[]{"chu", "n"} },
            { "xi",   new[]{"shi"} },         { "xia",  new[]{"sha"} },
            { "xie",  new[]{"she"} },         { "xiao", new[]{"sha", "o"} },
            { "xiu",  new[]{"shu"} },         { "xian", new[]{"she", "n"} },
            { "xin",  new[]{"shi", "n"} },    { "xiang",new[]{"sha", "n"} },
            { "xing", new[]{"shi", "n"} },    { "xiong",new[]{"sho", "n"} },
            { "xu",   new[]{"shu"} },         { "xue",  new[]{"shu", "e"} },
            { "xuan", new[]{"shu", "e", "n"} },{ "xun", new[]{"shu", "n"} },
            { "zha",  new[]{"ja"} },          { "zhe",  new[]{"je"} },
            { "zhi",  new[]{"ji"} },          { "zhai", new[]{"ja", "i"} },
            { "zhao", new[]{"ja", "o"} },     { "zhou", new[]{"jo", "o"} },
            { "zhan", new[]{"ja", "n"} },     { "zhen", new[]{"je", "n"} },
            { "zhang",new[]{"ja", "n"} },     { "zheng",new[]{"je", "n"} },
            { "zhong",new[]{"jo", "n"} },     { "zhu",  new[]{"ju"} },
            { "zhua", new[]{"ju", "a"} },     { "zhuo", new[]{"ju", "o"} },
            { "zhuai",new[]{"ju", "a", "i"} },{ "zhui", new[]{"ju", "i"} },
            { "zhuan",new[]{"ju", "a", "n"} },{ "zhuang",new[]{"ju", "a", "n"} },
            { "zhun", new[]{"ju", "n"} },
            { "cha",  new[]{"cha"} },         { "che",  new[]{"che"} },
            { "chi",  new[]{"chi"} },         { "chai", new[]{"cha", "i"} },
            { "chao", new[]{"cha", "o"} },    { "chou", new[]{"cho", "o"} },
            { "chan", new[]{"cha", "n"} },    { "chen", new[]{"che", "n"} },
            { "chang",new[]{"cha", "n"} },    { "cheng",new[]{"che", "n"} },
            { "chong",new[]{"cho", "n"} },    { "chu",  new[]{"chu"} },
            { "chua", new[]{"chu", "a"} },    { "chuo", new[]{"chu", "o"} },
            { "chuai",new[]{"chu", "a", "i"} },{ "chui", new[]{"chu", "i"} },
            { "chuan",new[]{"chu", "a", "n"} },{ "chuang",new[]{"chu", "a", "n"} },
            { "chun", new[]{"chu", "n"} },
            { "sha",  new[]{"sha"} },         { "she",  new[]{"she"} },
            { "shi",  new[]{"shi"} },         { "shai", new[]{"sha", "i"} },
            { "shao", new[]{"sha", "o"} },    { "shou", new[]{"sho", "o"} },
            { "shan", new[]{"sha", "n"} },    { "shen", new[]{"she", "n"} },
            { "shang",new[]{"sha", "n"} },    { "sheng",new[]{"she", "n"} },
            { "shu",  new[]{"shu"} },         { "shua", new[]{"shu", "a"} },
            { "shuo", new[]{"shu", "o"} },    { "shuai",new[]{"shu", "a", "i"} },
            { "shui", new[]{"shu", "i"} },    { "shuan",new[]{"shu", "a", "n"} },
            { "shuang",new[]{"shu", "a", "n"} },{ "shun",new[]{"shu", "n"} },
            { "re",   new[]{"re"} },          { "ri",   new[]{"ri"} },
            { "rao",  new[]{"ra", "o"} },     { "rou",  new[]{"ro", "o"} },
            { "ran",  new[]{"ra", "n"} },     { "ren",  new[]{"re", "n"} },
            { "rang", new[]{"ra", "n"} },     { "reng", new[]{"re", "n"} },
            { "rong", new[]{"ro", "n"} },     { "ru",   new[]{"ru"} },
            { "ruo",  new[]{"ru", "o"} },     { "rui",  new[]{"ru", "i"} },
            { "ruan", new[]{"ru", "a", "n"} },{ "run",  new[]{"ru", "n"} },
            { "za",   new[]{"za"} },          { "ze",   new[]{"ze"} },
            { "zi",   new[]{"ji"} },          { "zai",  new[]{"za", "i"} },
            { "zao",  new[]{"za", "o"} },     { "zou",  new[]{"zo", "o"} },
            { "zan",  new[]{"za", "n"} },     { "zen",  new[]{"ze", "n"} },
            { "zang", new[]{"za", "n"} },     { "zeng", new[]{"ze", "n"} },
            { "zong", new[]{"zo", "n"} },     { "zu",   new[]{"zu"} },
            { "zuo",  new[]{"zu", "o"} },     { "zui",  new[]{"zu", "i"} },
            { "zuan", new[]{"zu", "a", "n"} },{ "zun",  new[]{"zu", "n"} },
            { "ca",   new[]{"tsa"} },         { "ce",   new[]{"tse"} },
            { "ci",   new[]{"tsu"} },         { "cai",  new[]{"tsa", "i"} },
            { "cao",  new[]{"tsa", "o"} },    { "cou",  new[]{"tso", "o"} },
            { "can",  new[]{"tsa", "n"} },    { "cen",  new[]{"tse", "n"} },
            { "cang", new[]{"tsa", "n"} },    { "ceng", new[]{"tse", "n"} },
            { "cong", new[]{"tso", "n"} },    { "cu",   new[]{"tsu"} },
            { "cuo",  new[]{"tsu", "o"} },    { "cui",  new[]{"tsu", "i"} },
            { "cuan", new[]{"tsu", "a", "n"} },{ "cun", new[]{"tsu", "n"} },
            { "sa",   new[]{"sa"} },          { "se",   new[]{"se"} },
            { "si",   new[]{"su"} },          { "sai",  new[]{"sa", "i"} },
            { "sao",  new[]{"sa", "o"} },     { "sou",  new[]{"so", "o"} },
            { "san",  new[]{"sa", "n"} },     { "sen",  new[]{"se", "n"} },
            { "sang", new[]{"sa", "n"} },     { "seng", new[]{"se", "n"} },
            { "song", new[]{"so", "n"} },     { "su",   new[]{"su"} },
            { "suo",  new[]{"su", "o"} },     { "sui",  new[]{"su", "i"} },
            { "suan", new[]{"su", "a", "n"} },{ "sun",  new[]{"su", "n"} },
            { "yi",   new[]{"i"} },           { "ya",   new[]{"ya"} },
            { "ye",   new[]{"ye"} },          { "yao",  new[]{"ya", "o"} },
            { "you",  new[]{"yo", "o"} },     { "yan",  new[]{"ya", "n"} },
            { "yin",  new[]{"i", "n"} },      { "yang", new[]{"ya", "n"} },
            { "ying", new[]{"i", "n"} },      { "yong", new[]{"yo", "n"} },
            { "yu",   new[]{"yu"} },          { "yue",  new[]{"yu", "e"} },
            { "yuan", new[]{"e", "n"} },      { "yun",  new[]{"yu", "n"} },
            { "wu",   new[]{"u"} },           { "wa",   new[]{"wa"} },
            { "wo",   new[]{"wo"} },          { "wai",  new[]{"wa", "i"} },
            { "wei",  new[]{"we", "i"} },     { "wan",  new[]{"wa", "n"} },
            { "wen",  new[]{"we", "n"} },     { "wang", new[]{"wa", "n"} },
            { "weng", new[]{"we", "n"} },
        };

        internal static readonly Dictionary<string, string> DefaultPolyphoneMap = new() {
            { "chang da", "zhang da" }, { "chang jia", "zhang jia" },
            { "chang bei", "zhang bei" }, { "chang zi", "zhang zi" },
            { "chang guan", "zhang guan" }, { "sheng chang", "sheng zhang" },
            { "le qu", "yue qu" }, { "le dui", "yue dui" },
            { "le qi", "yue qi" }, { "le pu", "yue pu" },
            { "le zhang", "yue zhang" }, { "yin le", "yin yue" },
            { "le jie", "liao jie" }, { "da fu", "dai fu" },
            { "zhong xin", "chong xin" }, { "zhong fu", "chong fu" },
            { "zhong qing", "chong qing" }, { "huan shi", "hai shi" },
            { "zhe ji", "zhao ji" }, { "gan huo", "gan huo" },
        };

        internal static readonly HashSet<char> Punctuation = new() {
            '，', '。', '！', '？', '、', '；', '：', '“', '”', '‘', '’',
            '（', '）', '《', '》', '【', '】', '…', '—', '～', '·',
            ',', '.', '!', '?', ';', ':', '"', '\'', '(', ')',
            '[', ']', '{', '}', '<', '>', '/', '\\', '|', '`',
        };

        internal static readonly HashSet<char> LongMarks = new() { '~', '～', '—', 'ー' };

        internal static readonly Dictionary<char, (char baseChar, int tone)> ToneMarks = new() {
            { 'ā', ('a', 1) }, { 'á', ('a', 2) }, { 'ǎ', ('a', 3) }, { 'à', ('a', 4) },
            { 'ē', ('e', 1) }, { 'é', ('e', 2) }, { 'ě', ('e', 3) }, { 'è', ('e', 4) },
            { 'ī', ('i', 1) }, { 'í', ('i', 2) }, { 'ǐ', ('i', 3) }, { 'ì', ('i', 4) },
            { 'ō', ('o', 1) }, { 'ó', ('o', 2) }, { 'ǒ', ('o', 3) }, { 'ò', ('o', 4) },
            { 'ū', ('u', 1) }, { 'ú', ('u', 2) }, { 'ǔ', ('u', 3) }, { 'ù', ('u', 4) },
            { 'ü', ('v', 0) }, { 'Ü', ('v', 0) },
            { 'ǖ', ('v', 1) }, { 'ǘ', ('v', 2) }, { 'ǚ', ('v', 3) }, { 'ǜ', ('v', 4) },
            { 'ê', ('e', 0) }, { 'Ê', ('e', 0) },
            { 'ế', ('e', 2) }, { 'ề', ('e', 4) }, { 'ể', ('e', 3) },
            { 'ễ', ('e', 3) }, { 'ệ', ('e', 4) },
        };

        internal static readonly string[] DigitPinyin = {
            "ling", "yi", "er", "san", "si", "wu", "liu", "qi", "ba", "jiu"
        };


        // ------------------------------------------------------------
        // 文本处理
        // ------------------------------------------------------------
        internal static (string, int) ParseToneMarks(string s) {
            var sb = new StringBuilder(s.Length);
            int tone = 0;
            foreach (char c in s) {
                if (ToneMarks.TryGetValue(c, out var m)) {
                    sb.Append(m.baseChar);
                    tone = m.tone;
                } else {
                    sb.Append(c);
                }
            }
            string result = sb.ToString();
            if (result.Length >= 2) {
                char last = result[^1];
                char prev = result[^2];
                if (char.IsDigit(last) && char.IsLetter(prev)) {
                    int t = last - '0';
                    if (t >= 1 && t <= 5) {
                        tone = t;
                        result = result[..^1];
                    }
                }
            }
            return (result, tone);
        }

        internal static string ReplacePunctuation(string s) {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) {
                if (Punctuation.Contains(c)) sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        // ------------------------------------------------------------
        // 数字读法（v2.3.0 扩展）
        //   日期 2024-01-15 / 2024/01/15
        //   时间 12:30 / 12:30:45
        //   小数 3.14 / 0.5
        //   百分比 50% / 3.14%
        //   千位逗号 1,000
        // ------------------------------------------------------------
        internal static string ReplaceDigits(string s) {
            if (!s.Any(char.IsDigit)) return s;

            var sb = new StringBuilder();
            int i = 0;

            while (i < s.Length) {
                var dateMatch = DateRegex.Match(s, i);
                if (dateMatch.Success && dateMatch.Index == i) {
                    sb.Append(ReadDate(dateMatch));
                    i += dateMatch.Length;
                    continue;
                }

                var timeMatch = TimeRegex.Match(s, i);
                if (timeMatch.Success && timeMatch.Index == i) {
                    sb.Append(ReadTime(timeMatch));
                    i += timeMatch.Length;
                    continue;
                }

                if (char.IsDigit(s[i])) {
                    sb.Append(ReadNumberChunk(s, ref i));
                    continue;
                }

                sb.Append(s[i]);
                i++;
            }

            return sb.ToString().Trim();
        }

        private static string ReadNumberChunk(string s, ref int i) {
            int start = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == ',')) i++;

            bool hasDot = false;
            if (i + 1 < s.Length && s[i] == '.' && char.IsDigit(s[i + 1])) {
                hasDot = true;
                i++;
                while (i < s.Length && char.IsDigit(s[i])) i++;
            }

            string numStr = s.Substring(start, i - start).Replace(",", "");

            bool isPercent = false;
            if (i < s.Length && s[i] == '%') {
                isPercent = true;
                i++;
            }

            if (hasDot) {
                var parts = numStr.Split('.');
                string intPart = long.TryParse(parts[0], out var ip)
                    ? ReadCardinal(ip)
                    : ReadDigitByDigit(parts[0]);
                string decPart = ReadDigitByDigit(parts[1]);
                string result = intPart + " dian " + decPart;
                if (isPercent) result = "bai fen zhi " + result;
                return result;
            }

            if (isPercent) {
                if (long.TryParse(numStr, out var pct))
                    return "bai fen zhi " + ReadCardinal(pct);
                return "bai fen zhi " + ReadDigitByDigit(numStr);
            }

            return ConvertDigitsString(numStr);
        }

        private static string ReadDate(Match m) {
            string full = m.Value;
            char sep = full.Contains('-') ? '-' : '/';
            var parts = full.Split(sep);
            int year = int.Parse(parts[0]);
            int month = int.Parse(parts[1]);
            int day = int.Parse(parts[2]);

            return ReadYear(year) + " nian " +
                   ReadCardinal(month) + " yue " +
                   ReadCardinal(day) + " ri";
        }

        private static string ReadTime(Match m) {
            var parts = m.Value.Split(':');
            int hour = int.Parse(parts[0]);
            int minute = int.Parse(parts[1]);

            string result = ReadCardinal(hour) + " dian";
            if (minute > 0) result += " " + ReadCardinal(minute) + " fen";

            if (parts.Length > 2) {
                int second = int.Parse(parts[2]);
                if (second > 0) result += " " + ReadCardinal(second) + " miao";
            }
            return result;
        }

        private static string ReadYear(int year) {
            return ReadDigitByDigit(year.ToString());
        }

        private static string ReadCardinal(long num) {
            if (num == 0) return "ling";
            if (num < 0) return "fu " + ReadCardinal(-num);
            if (num > 999999999999L) return ReadDigitByDigit(num.ToString());

            var parts = new List<string>();

            if (num >= 100000000) {
                long yi = num / 100000000;
                parts.Add(ReadCardinal(yi) + " yi");
                num %= 100000000;
                if (num > 0 && num < 10000000) parts.Add("ling");
            }

            if (num >= 10000) {
                long wan = num / 10000;
                parts.Add(ReadCardinal(wan) + " wan");
                num %= 10000;
                if (num > 0 && num < 1000) parts.Add("ling");
            }

            if (num >= 1000) {
                long qian = num / 1000;
                parts.Add(DigitPinyin[qian] + " qian");
                num %= 1000;
                if (num > 0 && num < 100) parts.Add("ling");
            }

            if (num >= 100) {
                long bai = num / 100;
                parts.Add(DigitPinyin[bai] + " bai");
                num %= 100;
                if (num > 0 && num < 10) parts.Add("ling");
            }

            if (num >= 10) {
                long shi = num / 10;
                if (shi > 1) parts.Add(DigitPinyin[shi]);
                parts.Add("shi");
                num %= 10;
            }

            if (num > 0) parts.Add(DigitPinyin[num]);

            return string.Join(" ", parts);
        }

        private static string ReadDigitByDigit(string digits) {
            return string.Join(" ",
                digits.Where(char.IsDigit).Select(c => DigitPinyin[c - '0']));
        }

        private static string ConvertDigitsString(string digits) {
            var list = digits.Where(char.IsDigit).Select(c => c - '0').ToList();
            return ConvertDigitSequence(list);
        }

        internal static string ConvertDigitSequence(List<int> digits) {
            if (digits.Count == 1) return DigitPinyin[digits[0]];
            long num = 0;
            foreach (var d in digits) num = num * 10 + d;
            if (num == 10) return "shi";
            if (num < 20) return "shi " + DigitPinyin[num - 10];
            if (num < 100) {
                int t = (int)(num / 10);
                int o = (int)(num % 10);
                return o == 0
                    ? DigitPinyin[t] + " shi"
                    : DigitPinyin[t] + " shi " + DigitPinyin[o];
            }
            return string.Join(" ", digits.Select(d => DigitPinyin[d]));
        }

        internal static string StripLongMarks(string s) {
            return new string(s.Where(c => !LongMarks.Contains(c)).ToArray()).Trim();
        }

        internal static string StripDigits(string s) =>
            new string(s.Where(c => !char.IsDigit(c)).ToArray());

        internal static bool ContainsJapaneseKana(string s) {
            foreach (char c in s) {
                if ((c >= 0x3040 && c <= 0x309F) ||
                    (c >= 0x30A0 && c <= 0x30FF) ||
                    (c >= 0xFF66 && c <= 0xFF9D))
                    return true;
            }
            return false;
        }


        // ------------------------------------------------------------
        // 拼音解析
        // ------------------------------------------------------------
        internal static string[] ParsePinyin(string pinyin) {
            pinyin = new string(pinyin.Where(c => c >= 'a' && c <= 'z').ToArray()).ToLowerInvariant();
            if (string.IsNullOrEmpty(pinyin)) return null;

            if (pinyin == "n" || pinyin == "ng") return new[] { "N" };
            if (pinyin == "zh") pinyin = "zhi";
            else if (pinyin == "ch") pinyin = "chi";
            else if (pinyin == "sh") pinyin = "shi";

            if (pinyin.StartsWith("y")) {
                string rest = pinyin.Substring(1);
                if (rest == "i" || rest == "in" || rest == "ing") return new[] { rest };
                if (rest.StartsWith("u")) {
                    string after = "v" + rest.Substring(1);
                    if (Finals.Contains(after)) return new[] { after };
                    return null;
                }
                if (Finals.Contains(rest)) return new[] { "y", rest };
                return null;
            }

            if (pinyin.StartsWith("w")) {
                string rest = pinyin.Substring(1);
                if (rest == "u") return new[] { "u" };
                if (Finals.Contains(rest)) return new[] { "w", rest };
                return null;
            }

            if (Finals.Contains(pinyin)) return new[] { pinyin };

            foreach (var init in Initials) {
                if (pinyin.StartsWith(init)) {
                    string remaining = pinyin.Substring(init.Length);
                    if (Finals.Contains(remaining))
                        return new[] { init, remaining };
                }
            }
            return null;
        }


        // ------------------------------------------------------------
        // 假名转换
        // ------------------------------------------------------------
        internal static List<string> GenerateMoras(string[] cc, string final, Dictionary<string, string[]> fullPinyinMap) {
            var moras = new List<string>();

            string rawInitial = (cc != null && cc.Length > 0) ? cc[0] : "";
            string fullPinyin = rawInitial + final;

            if (fullPinyinMap.TryGetValue(fullPinyin, out var mapped)) {
                foreach (var m in mapped) moras.Add(ToKana(m));
                return moras;
            }

            string cons = "";
            if (cc != null && cc.Length > 0)
                cons = InitialMap.TryGetValue(cc[0], out var jc) ? jc : cc[0];

            var vowelSeq = GetJapaneseVowelSequence(final);
            if (vowelSeq.Count == 0) return moras;

            if (!string.IsNullOrEmpty(cons)) {
                string firstV = vowelSeq[0];
                vowelSeq.RemoveAt(0);
                if (firstV == "N") {
                    moras.Add(ToKana(cons + "u"));
                    moras.Add("ん");
                } else {
                    moras.Add(ToKana(cons + firstV));
                }
            }

            foreach (var v in vowelSeq) {
                if (v == "N") moras.Add("ん");
                else moras.Add(ToKana(v));
            }

            return moras;
        }

        internal static List<string> GetJapaneseVowelSequence(string pinyinFinal) {
            switch (pinyinFinal) {
                case "a": return new List<string> { "a" };
                case "o": return new List<string> { "o" };
                case "e": return new List<string> { "e" };
                case "i": return new List<string> { "i" };
                case "u": return new List<string> { "u" };
                case "v": return new List<string> { "yu" };
                case "er": return new List<string> { "a" };
                case "ai": return new List<string> { "a", "i" };
                case "ei": return new List<string> { "e", "i" };
                case "ao": return new List<string> { "a", "o" };
                case "ou": return new List<string> { "o", "o" };
                case "an": return new List<string> { "a", "N" };
                case "en": return new List<string> { "e", "N" };
                case "in": return new List<string> { "i", "N" };
                case "un": return new List<string> { "u", "N" };
                case "ang": return new List<string> { "a", "N" };
                case "eng": return new List<string> { "e", "N" };
                case "ing": return new List<string> { "i", "N" };
                case "ong": return new List<string> { "o", "N" };
                case "ian": return new List<string> { "i", "e", "N" };
                case "iang": return new List<string> { "i", "a", "N" };
                case "iong": return new List<string> { "i", "o", "N" };
                case "uan": return new List<string> { "u", "a", "N" };
                case "uang": return new List<string> { "u", "a", "N" };
                case "ueng": return new List<string> { "u", "e", "N" };
                case "van": return new List<string> { "yu", "e", "N" };
                case "vn": return new List<string> { "yu", "N" };
                case "ia": return new List<string> { "i", "a" };
                case "ie": return new List<string> { "i", "e" };
                case "iu": return new List<string> { "i", "u" };
                case "iao": return new List<string> { "i", "a", "o" };
                case "ua": return new List<string> { "u", "a" };
                case "uo": return new List<string> { "u", "o" };
                case "ui": return new List<string> { "u", "i" };
                case "uai": return new List<string> { "u", "a", "i" };
                case "ue": return new List<string> { "yu", "e" };
                case "ve": return new List<string> { "yu", "e" };
                default: return new List<string> { pinyinFinal };
            }
        }

        internal static string ToKana(string romaji) {
            if (string.IsNullOrEmpty(romaji)) return romaji;
            if (RomajiToKana.TryGetValue(romaji, out var kana)) return kana;
            return romaji;
        }

        // ------------------------------------------------------------
        // v2.4.0 假名 → 罗马音（兼容纯罗马音标注的音源）
        //
        // 音素器内部生成的别名一律是假名，纯罗马音标注的 oto.ini
        // （ka / a k a 这种）匹配不到，于是完全没有声音。
        // 这里把 RomajiToKana 反向展开成「一个假名 → 若干罗马音写法」，
        // 让匹配时可以把假名别名降级成罗马音再试一次。
        // ------------------------------------------------------------

        // 同一假名有多种罗马音写法时（じ = ji / zi），首选拼写放最前面
        private static readonly Dictionary<string, string> PreferredRomaji = new() {
            { "じ", "ji" }, { "ぢ", "ji" }, { "し", "shi" }, { "ち", "chi" },
            { "つ", "tsu" }, { "ふ", "fu" }, { "を", "wo" }, { "ん", "n" },
            { "ず", "zu" }, { "づ", "zu" },
        };

        // 训令式/日本式拼写：音源里偶尔出现 si / tu / hu 这类写法，
        // 只在「反查」时接受，不影响生成方向的罗马音表。
        private static readonly Dictionary<string, string> ExtraRomajiSpellings = new() {
            { "し", "si" }, { "ち", "ti" }, { "つ", "tu" }, { "ふ", "hu" },
            { "ぢ", "di" }, { "づ", "du" }, { "を", "o" },
            { "しゃ", "sya" }, { "しゅ", "syu" }, { "しょ", "syo" },
            { "ちゃ", "tya" }, { "ちゅ", "tyu" }, { "ちょ", "tyo" },
            { "じゃ", "jya" }, { "じゅ", "jyu" }, { "じょ", "jyo" },
            { "ぢゃ", "dya" }, { "ぢゅ", "dyu" }, { "ぢょ", "dyo" },
        };

        internal static readonly Dictionary<string, string[]> KanaToRomaji = BuildKanaToRomaji();

        private static Dictionary<string, string[]> BuildKanaToRomaji() {
            var acc = new Dictionary<string, List<string>>();
            foreach (var kv in RomajiToKana) {
                // "N" 和 "n" 是同一个音，只保留 n
                if (kv.Key == "N") continue;
                if (!acc.TryGetValue(kv.Value, out var list)) {
                    acc[kv.Value] = list = new List<string>();
                }
                if (!list.Contains(kv.Key)) list.Add(kv.Key);
            }

            var result = new Dictionary<string, string[]>();
            foreach (var kv in acc) {
                var ordered = kv.Value
                    .OrderBy(s => s.Length)
                    .ThenBy(s => s, StringComparer.Ordinal)
                    .ToList();
                if (PreferredRomaji.TryGetValue(kv.Key, out var preferred)) {
                    ordered.Remove(preferred);
                    ordered.Insert(0, preferred);
                }
                result[kv.Key] = ordered.ToArray();
            }

            foreach (var kv in ExtraRomajiSpellings) {
                if (result.TryGetValue(kv.Key, out var existing)) {
                    if (!existing.Contains(kv.Value)) {
                        result[kv.Key] = existing.Append(kv.Value).ToArray();
                    }
                } else {
                    result[kv.Key] = new[] { kv.Value };
                }
            }
            return result;
        }

        /// <summary>
        /// 把一个假名别名（可能是 みゃ 这种多假名拗音）展开成全部可用的罗马音写法。
        /// 认不出的字符（片假名、外来符号）直接返回空，交由调用方回退到原别名。
        /// 结果里同时包含「辅音元音分开」的写法（ka → k a），因为 VCV 音源常这么标注。
        /// </summary>
        internal static List<string> ToRomajiCandidates(string kana) {
            var result = new List<string>();
            if (string.IsNullOrEmpty(kana)) return result;

            if (KanaToRomaji.TryGetValue(kana, out var whole)) {
                AddUnique(result, whole);
            } else {
                // 贪心最长匹配：先试 3 个假名（拗音），再 2 个、1 个
                var segments = new List<string[]>();
                int i = 0;
                while (i < kana.Length) {
                    bool matched = false;
                    for (int len = Math.Min(3, kana.Length - i); len >= 1; len--) {
                        if (KanaToRomaji.TryGetValue(kana.Substring(i, len), out var variants)) {
                            segments.Add(variants);
                            i += len;
                            matched = true;
                            break;
                        }
                    }
                    if (!matched) return result;
                }
                if (segments.Count == 0) return result;

                var baseForms = segments.Select(s => s[0]).ToArray();
                AddUnique(result, new[] { string.Concat(baseForms) });
                // 只对一两段的别名做变体替换，避免组合爆炸（别名一般就是单 mora）
                if (segments.Count <= 2) {
                    for (int s = 0; s < segments.Count; s++) {
                        for (int v = 1; v < segments[s].Length; v++) {
                            var combo = (string[])baseForms.Clone();
                            combo[s] = segments[s][v];
                            AddUnique(result, new[] { string.Concat(combo) });
                        }
                    }
                }
            }

            // 追加「k a」这种带空格的写法，排在紧凑写法之后
            int compactCount = result.Count;
            for (int k = 0; k < compactCount; k++) {
                string spaced = SpaceSplitRomaji(result[k]);
                if (spaced != null) AddUnique(result, new[] { spaced });
            }
            return result;
        }

        /// <summary>把 ka 拆成 "k a"（供 a k a 这类 VCV 标注使用）；元音开头或单字符不拆。</summary>
        private static string SpaceSplitRomaji(string romaji) {
            if (string.IsNullOrEmpty(romaji) || romaji.Length < 2) return null;
            if ("aiueon".IndexOf(romaji[0]) >= 0) return null;
            if (romaji.Contains(" ")) return null;
            return romaji.Substring(0, 1) + " " + romaji.Substring(1);
        }

        private static void AddUnique(List<string> list, IEnumerable<string> values) {
            foreach (var v in values) {
                if (!string.IsNullOrEmpty(v) && !list.Contains(v)) list.Add(v);
            }
        }

        /// <summary>
        /// 展开一个别名的可替换写法：先 alias_overrides，再罗马音降级。
        /// 别名按空格分段处理，"a か" → "a ka" / "a k a"（VCV 前缀自动保留），
        /// "あ R" → "a R"（拖尾）；"-か"、"\*か" 里的 - 和 * 也按前缀处理。
        /// alias_overrides 的键仍按「最后一段的裸别名」匹配。
        /// </summary>
        internal static IEnumerable<string> ExpandAliasVariants(
                string alias,
                IDictionary<string, List<string>> overrides,
                bool romajiFallback) {
            if (string.IsNullOrEmpty(alias)) yield break;

            var tokens = alias.Split(' ');
            var emitted = new List<string>();
            var head = tokens.Length > 1 ? string.Join(" ", tokens, 0, tokens.Length - 1) + " " : "";

            string lastBare = SplitDecoration(tokens[tokens.Length - 1], out string lastDecoration);

            if (overrides != null && overrides.TryGetValue(lastBare, out var alternatives) && alternatives != null) {
                foreach (var alt in alternatives) {
                    if (string.IsNullOrEmpty(alt)) continue;
                    string candidate = head + lastDecoration + alt;
                    if (candidate != alias && !emitted.Contains(candidate)) {
                        emitted.Add(candidate);
                        yield return candidate;
                    }
                }
            }

            if (!romajiFallback) yield break;

            var perToken = new List<string[]>();
            foreach (var token in tokens) {
                string bare = SplitDecoration(token, out string decoration);
                var variants = ToRomajiCandidates(bare);
                if (variants.Count == 0) variants.Add(bare);
                perToken.Add(variants.Select(v => decoration + v).ToArray());
            }

            // 首选组合 + 每个位置各替换一次（别名一般只有 1~3 段，不会爆炸）
            var baseForms = perToken.Select(v => v[0]).ToArray();
            string combined = string.Join(" ", baseForms);
            if (combined != alias && !emitted.Contains(combined)) {
                emitted.Add(combined);
                yield return combined;
            }

            for (int i = 0; i < perToken.Count; i++) {
                for (int j = 1; j < perToken[i].Length; j++) {
                    var combo = (string[])baseForms.Clone();
                    combo[i] = perToken[i][j];
                    string candidate = string.Join(" ", combo);
                    if (candidate != alias && !emitted.Contains(candidate)) {
                        emitted.Add(candidate);
                        yield return candidate;
                    }
                }
            }
        }

        /// <summary>剥掉别名段前面的 - / * 装饰，返回裸别名并通过 out 返回装饰串。</summary>
        private static string SplitDecoration(string token, out string decoration) {
            decoration = "";
            if (string.IsNullOrEmpty(token)) return "";
            int i = 0;
            while (i < token.Length - 1 && (token[i] == '-' || token[i] == '*')) i++;
            decoration = token.Substring(0, i);
            return token.Substring(i);
        }

        internal static string ConvertToJapaneseVowel(string pinyinFinal) {
            if (string.IsNullOrEmpty(pinyinFinal)) return "-";
            if (pinyinFinal == "-" || pinyinFinal == "R") return pinyinFinal;

            var seq = GetJapaneseVowelSequence(pinyinFinal);
            if (seq.Count > 0) {
                var last = seq.Last();
                if (last == "N") return "n";
                return last.Last().ToString();
            }
            return pinyinFinal.Last().ToString();
        }

        internal static string GetLastJapaneseVowel(string mora) {
            if (string.IsNullOrEmpty(mora)) return "-";
            if (mora.EndsWith("ん")) return "n";
            if (mora.EndsWith("ゃ")) return "a";
            if (mora.EndsWith("ゅ")) return "u";
            if (mora.EndsWith("ょ")) return "o";

            char last = mora.Last();
            if ("あかさたなはまやらわがざだばぱ".Contains(last)) return "a";
            if ("いきしちにひみりぎじぢびぴ".Contains(last)) return "i";
            if ("うくすつぬふむゆるぐずづぶぷ".Contains(last)) return "u";
            if ("えけせてねへめれげぜでべぺ".Contains(last)) return "e";
            if ("おこそとのほもよろごぞどぼぽ".Contains(last)) return "o";
            return "-";
        }

    }
}