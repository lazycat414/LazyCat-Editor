# LazyCat-Editor

**English**

LazyCat-Editor is the companion editor for the LazyCat game engine, built on LazyCat-Core. It is developed with WPF (.NET 10) and runs on Windows x64 only. It provides scene editing, hierarchy and property panels, prefab management, 3D/2D gizmos, asset importing and packaging, undo/redo, and live preview. The engine viewport is embedded into WPF via DX interop, and a project launcher and dev runner are also included.

## Modules

- **LazyCat.Editor**: editor main program (WPF UI, docking panels, menus)
- **LazyCat.Services**: editor services for scenes, nodes, resources, undo, etc.
- **LazyCat.EditorImplement**: gizmos, asset importers, mesh optimization and other editor implementations
- **LazyCat.Interop**: DX9/DX11 interop for embedding the engine viewport into WPF
- **LazyCat.Launcher**: project creation and launch entry point
- **LazyCat.DevRunner**: dev-time runner process

## License

MIT License. See [LICENSE](LICENSE.txt) for details.

---

LazyCat-Editor 是 LazyCat 游戏引擎的配套编辑器，基于 LazyCat-Core 构建，采用 WPF（.NET 10）开发，仅运行于 Windows x64 平台。提供场景编辑、层级与属性面板、Prefab 管理、3D/2D 操纵器、资源导入与打包、撤销重做与实时预览等能力，引擎视口通过 DX 互操作嵌入 WPF，另含项目启动器与开发运行器。

## 模块

- **LazyCat.Editor**：编辑器主程序（WPF 界面、停靠面板、菜单）
- **LazyCat.Services**：场景、节点、资源、撤销等编辑器服务
- **LazyCat.EditorImplement**：操纵器、资源导入、网格优化等编辑器实现
- **LazyCat.Interop**：DX9/DX11 互操作，将引擎视口嵌入 WPF
- **LazyCat.Launcher**：项目创建与启动入口
- **LazyCat.DevRunner**：开发期运行器进程

## 许可

MIT License，详见 [LICENSE](LICENSE.txt)。
