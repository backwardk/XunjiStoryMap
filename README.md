# 寻迹江湖 · 活侠传剧情重游 Mod

带着这一局养成的赵活，回到想再走一遍的江湖旧事。按年月翻年卷，或从人物画像找到她的故事。到了岔路，选项、掷骰和交手都由你自己来。

> 仅适用于 Windows 64 位 Steam《活侠传》**Build 27412509**（`release_1.0.6001.5`）。动身前先另存一格。「继续游戏」会接上新剧情。

> **下载前先检查已有模组**
>
> **咖啡伴侣 3.9.1** 整合包使用 BepInEx 6。请用独立的 5 系环境。只关插件仍会留下 6 系加载器。
>
> **自由存档 LOMSave2 2.0.8** 同开会让「寻迹江湖」入口消失。退出游戏后只启用一个。
>
> [查常见模组、已测版本和排查办法](游戏版本兼容说明.md)

### 安装 v0.5.0

**[下载寻迹江湖安装器 · Windows x64（约 1.2 MB）](https://github.com/backwardk/XunjiStoryMap/releases/download/v0.5.0/XunjiStoryMap-v0.5.0-Build27412509-Setup.exe)**　[其他下载与校验](https://github.com/backwardk/XunjiStoryMap/releases/tag/v0.5.0)　[安装与卸载](安装与卸载说明.md)

**第一次装**　退出游戏，双击 `Setup.exe` 结尾的文件，核对游戏目录，点「安装寻迹江湖」。Windows 10 / 11 需 .NET Framework 4.8 或更高，无需 PowerShell 7。缺少前置时离线补齐 BepInEx 5.4.23.5，已有完整的 5.4.23.5 或 5.4.23.6 会沿用。装好后正常启动游戏，标题或自由行动时的 Esc 菜单都有入口。

**从 v0.4.1、v0.4.0 或 R497 更新**　退出游戏，打开新版安装器，核对目录后点「更新插件」。无需先卸载，原开关、配置和可用的回退记录都会保留。旧脚本安装的玩家请保留原解压目录，按[接入步骤](安装与卸载说明.md)导入备份。

**从介绍视频过来**　也可以按视频下载 [Setup.zip](https://github.com/backwardk/XunjiStoryMap/releases/download/v0.5.0/XunjiStoryMap-v0.5.0-Build27412509-Setup.zip)，解压到游戏目录外的新文件夹，双击「寻迹江湖.cmd」。它打开的是同一份 EXE，任选一种下载即可。

**已经用 Gloss Mod Manager 或手动管理**　已有可用的 BepInEx 5 x64 时下载 [Plugin.zip](https://github.com/backwardk/XunjiStoryMap/releases/download/v0.5.0/XunjiStoryMap-v0.5.0-Build27412509-Plugin.zip)，用原工具管理。在 GMM 2.3.3 选择《活侠传》，直接导入 ZIP，识别为 plugins 后安装。已核对 GMM 识别和文件操作，未做桌面端实测。请勿导入 Setup 或让两个工具同时管理插件。[手动安装与更新](installer/desktop/管理器.md)

## 战后去向

部分决斗开始后，等招式亮起，点「如何应战」看打法，或点「战后去向（剧透）」挑一条路。唐门内战先打开暂停菜单。只想自己打，照常出招就行。

- **后续**会接着走剧情。**分支**还有后面的选择。**结局**会结束本局，进战前请另存一格。
- 选好后先看确认页。想改主意，点「继续交手」。唐门内战有些选项会改变道德和立场，确认前会列出变化。
- 同一场战斗，前情不同，能走的路也不同。有些去向只在前几个回合出现。小梅行刺若列出两个结局，确认页会写出各自对应的回答，到时由你亲自选。

本次加入半雨屏初战与再战、云裳栈道、真假大师兄、小竹护卫、唐门内战、小梅行刺，共七个战点。普通战斗保持原样。

## 凭记忆找剧情

只记得龙湘和赵活逛过夜市？从卷首点「查找」，输入「龙湘上元」或「龙湘 逛街」。点左侧结果，右边会列出对应的篇章、时日和出发点。先看前情，再决定要不要动身。按 Esc 会回到刚才选中的那一条。

![查找龙湘上元，右侧显示上元出游的起点](docs/screenshots/search.png)

- **找一场不同来路的战斗**　搜「唐门内战」，看题名下的「承接」。要从下山叫人那一路进，可以直接搜「唐门内战 下山找人」。
- **查一段见闻**　搜「上官萤」或「魏菊」。共通见闻可翻看，写着「须亲往」的活动要在原版地点触发。
- **找结局**　点「结局（剧透）」才显示结局线索。想重走一段，先从列出的前情动身，具体结局取决于原版条件和自己的选择。

册内选中的条目现在用纯色衬字。原版标题和系统菜单里的「寻迹江湖」仍与其他原版按钮一致。

## 实机预览

### 卷首 · 从九个人的画像翻起

每屏显示五至七人，点画像看她的故事。滚轮、横条和箭头都能翻页，键盘或手柄移到哪一位，姓名两边就会亮起朱色记号。

![卷首横卷，九人可左右翻看](docs/screenshots/overview.png)

### 年卷 · 按年月找剧情

沿着年卷往右翻。到了第二年十二月，点开「掌门苏醒」，就能看到接下来的分岔。

![年卷横向时间线，掌门苏醒后展开三条去路](docs/screenshots/timeline.png)

| 人物志 · 跟着龙湘找故事 | 剧情跳转 · 选从哪一幕开始 |
| :--- | :--- |
| ![龙湘的感情线与相关大事件](docs/screenshots/long-xiang.png) | ![掌门苏醒与唐门内战的章节入口](docs/screenshots/chapter.png) |
| 点龙湘的画像，找到「上元同行」。 | 想直接进唐门内战？点「选择起点」，挑一条来路。 |
| ![上元同行的出发画面](docs/screenshots/lantern-festival.png) | ![从掌门苏醒开始，或走三条不同来路进入唐门内战](docs/screenshots/starting-points.png) |

<details>
<summary>展开看动身确认、人物见闻和详录（含轻微剧透）</summary>

| 龙湘 · 调整前情 | 唐门内战 · 确认来路 |
| :--- | :--- |
| ![确认采用前先看龙湘的同行和好感变化，含轻微剧透](docs/screenshots/adjust.png) | ![沿用本局，动身前核对来路与风险](docs/screenshots/review.png) |
| 上官萤 · 拜见唐世伯 | 章节细目 · 掌门醒转 |
| ![上官萤拜见唐世伯的见闻梗概](docs/screenshots/sg.png) | ![掌门醒转的梗概与出发入口](docs/screenshots/chapter-parts.png) |

详录按年份分章。先读一句引子，想看经过再点「看梗概（剧透）」。换段或返回会收起梗概。翻看不会改变经历记录，也不会替你作选择。

![小师妹招亲，选中栈道遇险后可查出发点](docs/screenshots/detail.png)

</details>

查找、上官萤见闻、章节细目和详录取自 v0.4.1。其余画面来自同一游戏 Build 的早期实机记录，部分按钮和题名略有不同。

### 没有存档时

在年卷选好起点，点「新建人物」。留空沿用初值，核对空槽再启程。已有进度时，也可以直接读取原版存档。

| 选择起点 | 设定人物 |
|---|---|
| ![无存档时的年卷起点](docs/screenshots/empty-route.png) | ![新建人物的难度和属性设定](docs/screenshots/new-role.png) |

在核对页按 Esc，先回到设定页修改。再返回才取消这次设定。

## 从哪里动身

- **用本局人物**　读档后等到自由行动，按 Esc，选「寻迹江湖」。在标题也能先翻册、读取存档或新建人物。
- **找一件事**　按年月看年卷。比如第二年选「掌门苏醒与唐门内战」，点「选择起点」，再挑一条来路。
- **找一个人**　卷首九人按收录片段数排列，横向滚动即可找到画外的画像。点魏菊或上官萤，也能逐段翻看她们的见闻。感情默认沿用本局。想改前情，先看变化再确认。「见闻」只供查阅。
- **查漏补缺**　详录按年份、篇章收录 19 篇、131 段、96 条来路。经历标记取自原版保留的跨周目记录。部分剧情仍需原版前情和选择，崆峒的三处约期要回校内等候。
- **亲自交手**　部分战斗可在开战前点「原样交手」或按 F8、手柄 L3，切换「稍减伤势」。只对主角本场受到的普通伤害生效，默认关闭。

[剧情与人物覆盖清单](剧情与人物覆盖清单.md)含剧透。

## 致谢

感谢《活侠传》制作团队，也感谢以下模组作者和贡献者分享经验。

| 参考模组 | 作者 | 参考内容 |
| --- | --- | --- |
| [咖啡伴侣 · LOMAssistant](https://github.com/kevinnie2003/LOMAssistant) | kevinnie2003 | 人物关系标记和时间线分组，用于核对感情分支与年卷分岔 |
| [自由存档 · LOMSave](https://github.com/NothingNullNull/LOMSave) | NothingNullNull | 原版存读流程和读回后的状态比对 |
| [剧情随行 · Mortal Story Workbench](https://github.com/xiaozhanshang/MortalStoryWorkbench) | xiaozhanshang | 事件筛选、返回时保留浏览位置 |
| [知天命 · MortalControlMyDestiny](https://github.com/YaN9Yu96/MortalControlMyDestiny) | YaN9Yu96 | 剧情条件提示 |
| [lom_modkit](https://github.com/mohui666/lom_modkit) | mohui666 | 保存点与实际存档槽位的对应 |

上述五个模组无需另装。具体参考版本、代码位置及加载器许可见[参考与致谢](参考与致谢.md)。

本版还参考了 [BepInEx.ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager) 的配置管理和 [UnityExplorer](https://github.com/sinai-dev/UnityExplorer) 的界面输入处理。仅参考交互与设计方法。

## 反馈与协作

欢迎在 [Issues](https://github.com/backwardk/XunjiStoryMap/issues) 留下游戏 Build、模组版本、出发篇章与来路、复现步骤及实际结果。涉及后续情节时请标明剧透。请勿公开个人存档或含隐私的日志。

源码仅含玩家插件及重建所需的模板和工具，游戏素材由本机提供。新增人物和来路的维护示例见下文。

## 本地重建

使用 Windows x64、Python 3.11 及以上、.NET SDK 8、.NET Framework 4.8 引用程序集包 Microsoft.NETFramework.ReferenceAssemblies 1.0.3。本次核对使用 SDK 8.0.424。加载器用 [BepInEx 5.4.23.5 Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5)，解压到源码树外即可。游戏与加载器均由使用者提供。相关许可见[参考与致谢](参考与致谢.md)。

在本目录运行 PowerShell，将两个示例路径换成本机目录。

```powershell
py -3.11 -B -m unittest -v test_build
py -3.11 -B build.py --game "../Games/LegendOfMortal" --core "../Tools/BepInEx/core"
```

对外版本按主版本、次版本、修订版本标记。内部的 revision 仅用于追溯构建。目标 Build、release、原版文件、加载器、内嵌资源和参照候选摘要都在 inputs.json。首次构建需要还原 NuGet 包，已有缓存时可加 --offline。构建不启动游戏，不写入游戏目录。输出为 bin/Release/net48/Xunji.StoryMap.dll。玩家版开启确定性编译，不写入本机调试路径或本地仓库提交号。请在源码目录运行 dotnet --version 确认实际使用的 SDK。核对发布包请以发布清单为准。

src 存放玩家源码，templates 保存剧情表和少量含选项的源码模板。build.py 按剧情键、可选的片段起点与长度、UTF-8 摘要从本机 level0 取相符原文，校验还原的八份资源及源码模板，写入 generated 后编译。请勿提交 generated、bin、obj、游戏文件或存档。修改模板时可用 --development 跳过模板输出摘要，游戏和加载器仍需匹配。开发产物须重新审核。

## 与发布包核对

v0.5.0 使用新版插件。以下命令使用 Plugin.zip 解压出的文件核对 DLL。假设插件包解压到源码同级的 Release 文件夹，BepInEx 沿用上文使用的副本。

```powershell
pwsh -NoProfile -File ./tools/Verify-Release.ps1 -RequireExact -PublishedDll "../Release/BepInEx/plugins/XunjiStoryMap/Xunji.StoryMap.dll" -Core "../Tools/BepInEx/core"
```

## 重建安装器

[安装器源码与测试](installer/desktop)位于 `installer/desktop`。Windows 10 / 11 x64、.NET Framework 4.8、.NET SDK 8 和 Python 3.11 以上可重建。将 [R496 原版 Setup.zip](https://github.com/backwardk/XunjiStoryMap/releases/download/v0.4.0-r496/XunjiStoryMap-R496-Build27412509-Setup.zip) 放在源码目录旁，提供已核定的配置、许可与 BepInEx 5.4.23.5。另用上一步重建的 v0.5.0 玩家 DLL 和本仓库的剧情清单。构建前会校验整个 ZIP 的 SHA256，不运行包内脚本。

```powershell
py -3.11 -B installer/desktop/build.py ../XunjiStoryMap-R496-Build27412509-Setup.zip ../v0.5.0 --plugin ./bin/Release/net48/Xunji.StoryMap.dll
```

生成单文件 EXE、包含相同 EXE 的兼容 ZIP、标准 Plugin.zip 和校验和。安装器使用 Windows 自带的 .NET Framework，安装和修复无需联网。「检查更新」只访问项目公开版本。未指定签名证书。旧版的 PowerShell 源码保留在 installer 根目录供追溯。

开发者可加 `--test` 生成 TestPublished.exe（直接引用发布 EXE）及 Checks.exe（另带故障注入）。完整测试各需要九个参数，依次为新的空白测试目录、R495 插件 DLL、BepInEx 5.4.23.6 x64 原 ZIP、旧入口 version.dll、旧插件 MortalStoryMap.dll 0.3.41、R497 安装器、v0.4.0 安装器、R496 插件 DLL 和 R491 插件 DLL。测试只在自建的模拟游戏目录操作。勿分发测试程序。

只核对 v0.4.1 升级与回退时，可运行 `TestPublished.exe --upgrade041 <新空目录路径> <v0.4.1安装器> <R495插件DLL> <R491插件DLL>`。测试目录须尚未创建。

## 怎么增补一条来路

以赴宴来路 route:M2004_01@M2000_01 为例。在 templates/Xunji.RouteJumps.json.in 查前情 M2000_01、第一年十一月上旬和三师兄献画 M20003=3。核对脚本 ch2_2_4_1 与对应原版条件，再对照 RouteChart 连线及 Catalog 中的章节。不要把单条来路的前情写进所有赴宴分支。

先预览，取消后检查人物、时间、道具、武学和任务均未变。确认时只准应用已核前情，检查本局人物数值沿用。由原版处理后续选择、战斗和去向。分别核对分岔的出口与任务变化。可继续时用独立空槽另存，回标题读回后再行动一次。另验战败时可读回战前档。不要提交验收档。

游戏更新后先比对脚本、人物标记、条件和后继，再更新 inputs.json 与 src/contracts/ProductBuild.g.cs 及相应表。新人物先登记 Catalog 与事件关联，再补 RomanceBranches 和 RomanceEntryContexts。新支线从原版任务或活动接入。未实装内容保留在维护计划里。确定可达并能继续游玩后才开放入口。修改后核对单元测试、八份资源、玩家输入、存读和受影响分支，重新冻结对应摘要。

## 许可

项目自有代码依 [MIT 许可](LICENSE) 发布。游戏内容与第三方组件的权利归各自权利人。
