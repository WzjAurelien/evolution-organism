# v20 归档与独立运行

2026-10-23停止开发，当前版本0.20.0。这是仍有未完成能力的生态模拟Demo，功能边界见v1/NEXT_IMPROVEMENTS.md。

## 打开游戏

在本机双击根目录 `打开演化试玩.command`。脚本优先启动本机 `~/Applications/EvolutionOrganismDemo.app`；未安装时依次回退到Release包中的 `Game/EvolutionOrganismDemo.app` 和重新构建的 `v1/evolution-organism/Builds/EvolutionOrganismDemo.app`。整个.app包必须保留，不能只取出其中一个可执行文件。

本机实际游戏放在 `~/Applications/EvolutionOrganismDemo.app`，避开桌面iCloud给.app自动附加的Finder元数据；项目Game中的同名应用链接已移除，避免搜索出现重复入口；Game只保留文件校验清单。本机可直接双击Applications中的游戏，原启动脚本也继续有效。Release包中的Game包含真正的完整应用，不是指向本机的链接。

运行需要Apple Silicon Mac和macOS 12及以上；不需要Unity编辑器、Hub、CLI或开发环境。安装Unity编辑器是否存在不会影响已经构建好的游戏。Unity编辑器和Unity Hub已由用户卸载。归档时修复了原运行库签名，并重新进行本地ad-hoc签名和完整校验，游戏程序集不变；这不是Apple Developer ID公证发行包。以后若想修改源码或重新构建，再安装Unity 6000.6.5f1及相应依赖。

## 存档

本机正式世界目录为 `~/Library/Application Support/Zijin/Evolution Organism Demo/v19-playground/`，主文件world.json、上一次有效备份world.json.bak；如果创建过新世界，还需保留world-new-*.json及world.json.session选择记录。当前生物和进度不写入Git或Release。

保留该应用数据目录中的实际历史世界与恢复副本，清理的仅是明确的v18-ui-qa/v19-ui-qa、缓存、临时文件及日志。卸载编辑器时不要选择第三方清理器的“连同所有游戏数据删除”。换电脑请另外复制整个应用数据目录；下载Release不会携带个人世界。

## Git与游戏备份

源码仓库：https://github.com/WzjAurelien/evolution-organism （私有）。保留Assets、Packages、ProjectSettings、源码、文档、复现工具和初始世界。Game中的二进制不进Git历史；完整可运行游戏包在同仓库v0.20.0 Release：

https://github.com/WzjAurelien/evolution-organism/releases/tag/v0.20.0

Release游戏包包括Game目录、启动脚本、初始世界及本说明。下载后解压到普通文件夹运行即可，不需要克隆源码仓库。个人存档需自行带走。

## 清理与恢复开发

清理项为Unity工程的Library（包括原链接指向的专用Unity缓存）、Library 2、Temp、Logs、obj、UserSettings、自动生成的IDE项目文件、历史Validation输出、两份旧.app、Builds中的非发布调试副本、Python缓存和应用专用UI测试数据。保留最终报告摘要于docs/release-v20；文档里旧Validation路径只作为历史位置。

未来恢复开发：克隆仓库，在Unity Hub打开v1/evolution-organism，使用6000.6.5f1等待重新生成Library和还原包依赖，打开Assets/Scenes/EcologyDemo.unity。通过Tools → Ecology → Build macOS Demo重新构建。启动脚本优先使用本机Applications里的已安装游戏；测试新构建请直接启动Builds中的应用或明确替换Game，先备份存档。

## 归档验证

清理前被删除项目的本地分配空间约1.68GiB（约1.81GB），其中部分历史文件此前已被iCloud腾空，逻辑大小约1.87GiB，不把它们重复计算为本次释放空间。删除缓存后，在编辑器未运行时以原世界副本打开独立游戏窗口并运行15秒，模拟继续推进，正式存档51份的SHA256均未改变。代码签名校验通过。游戏保持原始0.20.0程序集，只修复签名，没有更改玩法。验收见docs/release-v20/archive-runtime.json与archive-cleanup.json。
