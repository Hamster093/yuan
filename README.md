# yuan

Unity 2022.3.62f2c1 学习项目，主场景 + Mirror 联机 + 申鹤角色模型。

## 仓库里有什么

| 路径 | 内容 |
| --- | --- |
| `Assets/Scenes` | 主场景 |
| `Assets/Mirror` | Mirror Networking v96.11.6（官方 .unitypackage 导入） |
| `Assets/Mirror/Examples` | 仅保留 `BenchmarkPrediction`、`Snapshot Interpolation`、`LagCompensation` 三个核心示例 |
| `Assets/Shenhe` | 申鹤角色：FBX / 材质 / 贴图 / 预制体 + 导入辅助脚本 |
| `Assets/ScriptTemplates` | 脚本模板 |
| `Packages/manifest.json` | 包依赖 |
| `ProjectSettings/` | 项目设置（含 Mirror 相关设置） |

## 仓库里没有的

- `Assets/PolygonFantasyKingdom`（273 MB / 13335 文件）：第三方资源包，不入库。重新拉下来后放回 `Assets/PolygonFantasyKingdom` 即可，Unity 会重新导入。
- `Library/`、`Temp/`、`Logs/`、`UserSettings/` 等 Unity 生成目录，已由 `.gitignore` 排除。
- `*.csproj` / `*.sln`：由 Unity 根据 `Assembly-CSharp` 等程序集自动生成。

## 从零恢复项目

1. 用 Unity Hub 以 **2022.3.62f2c1** 打开本目录，等待包恢复与首次导入。
2. 把 PolygonFantasyKingdom 资源包放回 `Assets/`。
3. 打开 `Assets/Scenes` 下的主场景。

## 素材授权提醒

`Assets/Shenhe` 内的模型为 miHoYo 版权素材，配布说明明确 **禁止二次配布、禁止商用**。
因此本仓库**不要推送到公开远程**（GitHub 公开库等），否则等同于对外分发该模型。
建议保持本地仓库，或只推送到私有远程。
