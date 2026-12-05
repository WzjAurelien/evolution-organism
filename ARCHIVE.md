# v20 归档与独立运行

项目于 2026-10-23 停止开发并归档，最终版本为 0.20.0。生态模拟 Demo 的功能边界见 [未完成能力](v1/NEXT_IMPROVEMENTS.md)。

## 打开游戏

从 [v0.20.0 Release](https://github.com/WzjAurelien/evolution-organism/releases/tag/v0.20.0) 下载并解压 macOS 游戏包，双击解压目录中的 `打开演化试玩.command`。启动脚本使用同目录的 `Game/EvolutionOrganismDemo.app`。从源码重新构建时，仓库中的启动脚本也可启动 `v1/evolution-organism/Builds/EvolutionOrganismDemo.app`。请保留完整的 `.app` 包以及目录中的 `Playgrounds/` 初始世界。

独立游戏需要 Apple Silicon Mac 和 macOS 12 或以上，无需安装 Unity。归档时修复了运行库签名，并对完整应用进行了 ad-hoc 签名和校验。Release 使用 ad-hoc 签名，未经过 Apple Developer ID 公证。

## 存档

启动脚本将试玩进度放在游戏的应用数据目录下。可在 Finder 中打开当前用户资源库的 `Application Support`，按游戏包中 `Contents/Resources/Data/app.info` 所列的公司名和产品名找到子目录。试玩使用其中的 `v19-playground/`。

备份或换电脑时，请复制整个 `v19-playground/`。其中 `world.json` 是默认存档，`world.json.bak` 是上一次有效备份。另建的世界使用 `world-new-*.json`，`world.json.session` 记录上次选择。Git 和 Release 只分发初始世界。

从源码重新构建的应用与 Release 使用相同的公司名和产品名。通过启动脚本打开任一版本时，可继续使用原有的 `v19-playground/` 存档。

## 源码与构建

Git 保留 Unity 的 `Assets/`、`Packages/` 和 `ProjectSettings/`，以及设计文档、复现工具和初始世界。macOS 二进制通过 Release 分发。Unity 缓存、构建中间文件、历史验收输出、调试构建和临时测试数据已清理。文档中的历史 `Validation/` 路径对应的验收摘要见 [docs/release-v20](docs/release-v20/README.md)。

从源码运行或构建请按 [README 的运行步骤](README.md#运行步骤) 操作。若同时保留 Release 和源码构建，请在各自目录中启动对应的游戏。

## 归档验证

清理缓存后，曾用独立游戏打开世界副本并运行 15 秒，确认模拟继续推进，正式存档的 SHA-256 均未改变。代码签名校验通过，游戏程序集与原始 0.20.0 一致。验收记录见 [运行验证](docs/release-v20/archive-runtime.json) 和 [清理记录](docs/release-v20/archive-cleanup.json)。
