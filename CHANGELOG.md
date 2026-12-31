# Changelog

本项目的重要变更都记录在此文件。

格式基于 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.0.0/)，
版本号遵循 [Semantic Versioning 2.0.0](https://semver.org/lang/zh-CN/)。

> \*\*版本号说明\*\*：v2.1.7 及以前的历史版本号未严格遵循 SemVer
> （例如 v2.1.7 按 SemVer 应为 MINOR 递增，即 v2.2.0）。
> 历史版本与 tag 不重写，自 \*\*v2.2.0\*\* 起严格执行 SemVer 2.0.0。
> 历史条目在没有确切发布日期时不标注日期。
> 
> \*\*`## \[Latest] X.Y.Z`\*\*：CI 构建安装包时读取的唯一版本来源。
>   发新版时把 `\[Latest]` 头衔移到新条目上，旧条目改为 `## X.Y.Z`。
>   两个 `\[Latest]` 同时存在时，CI 只取文件中靠上的那一个。

## [Latest] 2.5.0

### Added

* **一键转换为谐音**：在钢琴卷帘里右键音符 →「外部」→
  「ZH→JA 转谐音（整轨）」/「ZH→JA 转谐音（选中）」，
  把中文歌词直接改写成日语假名，一个音符只放一个假名，多出来的假名自动拆成新音符
  （新 DLL：`MyZHtoJAKanaEdit.dll`，按 OpenUtau **v0.1.577.28+** 的 Doc 模型接口编译；
  更老的宿主加载这个 DLL 时会跳过它，音素器不受影响）
* 拆音符按原音符时值等比分配，总时值不变，撤销一次全部回退
* 整轨模式覆盖该轨道的所有片段（Part），不是只转当前片段
* 转换后自动跳过：伴奏标记（`-` / `R` / `+`）、已有假名的音符、带音素提示（`歌词[音素]`）的音符
* 新增 `KanaConverterTests`（假名拆分、多音字上下文、时值分配）、
  `KanaBatchEditTests`（把假名写回 Doc 片段：单假名改词、多假名拆音符、总时值不变、排序）
  与 `KanaEditAssemblyTests`（校验转谐音程序集的菜单注册契约）

### Changed

* 配置加载与 UI 探测抽成 `Zh2JaSettings` / `Zh2JaUi`，音素器与转谐音共用同一份映射逻辑
* 版本号 / 日志里的版本标识同步到 2.5.0

## 2.4.0

### Added

* **兼容纯罗马音标注的音源**：以前只认假名别名（`か`/`お`），oto.ini 里写
`ka`、`a k a`、`a R` 的音源完全匹配不到、一片无声。现在音素器会先把假名别名
降级成罗马音再查一遍 oto，`ka`（CV）、`a k a`（VCV，前缀自动保留）、`a R` /
`a -` / `a k`（拖尾）都能命中；假名音源不受影响，仍然优先进假名。
罗马音写法会同时尝试 `ka`、`k a`、以及 `si`/`tu`/`hu` 这类训令式拼写，
`ん`/`を` 等歧义音（`n`/`wo`/`o`）也都覆盖。
* 新配置项 `romaji_fallback`（默认 `true`），设为 `false` 可关闭该降级。
* 新增云编译自动化测试工作流 `.github/workflows/tests.yml`：push / PR 自动编译并
跑全部单元测试，另外单独跑「罗马音音源兼容」与「程序集卫生」两组关键用例，
每周定时跑一次以防 OpenUtau 上游变动。

### Fixed

* 拖尾音符的音素选择（`a R` / `a -` / `a k`）现在也走 `alias_overrides` 与
罗马音降级，之前这里绕过了别名展开，配置对拖尾无效。

## 2.3.2

### Fixed

* **修复 OpenUtau Mobile 上音素器完全无法使用**：`SetSinger` 直接抛
`System.TypeLoadException: Could not resolve type with token 0100004f from typeref
(expected class 'System.PlatformID' in assembly 'System.Runtime')`，导致任何歌手都
报 "failed to set singer"、一个音也发不出来。
根因是 `UiCompat` 用 `Environment.OSVersion.Platform != PlatformID.Win32NT` 判断
平台；`System.PlatformID` 在 .NET 上是 `System.Runtime` → `System.Runtime.Extensions`
的转发类型，.NET for Android 运行时里缺少该转发目标，JIT 编译该方法时即失败。
现在改用 `OperatingSystem.IsWindows()`，并把平台判断与 Win32 P/Invoke 隔离到
`[MethodImpl(NoInlining)]` 的独立方法里，`try/catch` 放在调用点，
移动端只会退化为「不使用原生弹窗」，不再影响音素器本身。

### Added

* 新增回归测试 `AssemblyHygieneTests`：扫描编译产物元数据，禁止再出现
`System.PlatformID` 类型引用，防止同类问题复发。
## 2.3.1

### Changed

* 安装程序界面美化：加入左侧大图、右上角小图、自定义欢迎文案
* 安装包启用自定义图标（icon.ico）

### Fixed

* 修复 SetUp 阶段因空歌词导致的崩溃
* 添加 zho 兜底映射，解决 o / 哦 被误判为 zho 的问题

## 2.3.0

### Added

* 数字读法扩展：支持日期（`2024-01-15`）、时间（`12:30`）、小数（`3.14`）、
百分比（`50%`）、千位逗号（`1,000`）
* 补充 `NumberReadingTests` 单元测试

## 2.2.2

### Fixed

* `LightToneChars` 误把感叹词（啊/呀/哦/咯/嘛/啦/哎/哇）当作轻声处理，
导致「哦」等字无声。现在只保留语法助词（的/了/着/呢/吧/吗）。

## 2.2.1

### Fixed

* 安装向导显示旧版本号 2.1.7 的问题

## 2.2.0

### Changed

* 项目结构重组：源码移至 `src/`，脚本移至 `build/`，文档移至 `docs/`
* 历史 DLL / 安装包 / docx 移出 Git，改由 GitHub Release 管理
* README 全面清理，版本历史迁移至本文件

### Added

* xunit 单元测试项目与 `openutau-cn-to-ja.slnx` 解决方案
* GitHub Actions CI：编译 → 测试 → Inno Setup 安装包（`build/fetch-deps.ps1` 自动拉取依赖）
* CONTRIBUTING.md（Conventional Commits + SemVer + 发版检查单）
* `zh2ja.yaml` 模板补充 `use\_wildcard` 键
* 全部标准音节的 `ParsePinyin` 回归测试

### Fixed

* 修复 `yuan` 拼音解析返回 null 导致该音节无声的缺陷（`Finals` 表补 `van` 项，输出 ゆえん）

## [2.1.7](https://github.com/styisme/openutau-cn-to-ja/releases/tag/v2.1.7) - 2026-10-02

### Added

* 通配符 `\*` 过渡音素支持（Defoko 等 CV 音源），可通过 `use\_wildcard` 开关控制

## \[2.1.6]

### Fixed

* 修复 `nasal\_mode=none` 不生效的 bug

### Changed

* short 模式改用 KOtoJA 风格「末尾固定毫秒」逻辑（默认 120ms / 有下音符 180ms）
* 默认 `nasal\_mode` 改为 `short`

### Added

* 新增 `nasal\_ms` 配置
* 提供 Inno Setup 安装包

## \[2.1.5]

### Added

* `nasal\_mode` 三档开关（none / short / full）

## \[2.1.4]

### Changed

* 尝试 position 后移压缩鼻音（效果有限）

## \[2.1.3]

### Fixed

* ou 韵母 o+u → o+o（避免像 who）

### Changed

* 鼻音默认省略

## \[2.1.2]

### Fixed

* 修复 yu 键重复
* dya/dyu/dyo 改 じゃ 系

### Added

* 新增 `disable\_vcv`

## \[2.1.1]

### Added

* 内置 RomajiToKana 映射表

### Fixed

* 修复拗音拆分

## \[2.1]

### Changed

* FullPinyinMap 重构为音节级数组

## \[2.0]

### Fixed

* 修复拼音轻声误判

### Changed

* 精简多音字表

## \[1.3]

### Added

* 声调时长 / 轻声 / 叠字 / 一不变调 / 别名覆盖 / C4 UI

## \[1.2]

### Added

* 标点 / 数字 / 儿化 / YAML 配置 / 别名缓存

## \[1.1]

### Added

* 完整拼音优先 + 多音节输入

## \[1.0]

### Added

* 首版：拼音 → 假名

