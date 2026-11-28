**简体中文** | **[English](README-en.md)**

<div align="center">
    <img width="700" src="./Logo/Logo.png" alt="ContextMenuManager">
</div>
<h1 align="center">ContextMenuManager</h1>
<h4 align="center">Windows 右键菜单管理器</h4>

<div align="center">

[GitHub Releases][releases] · [更新日志](CHANGELOG.md) · [问题反馈][issues]

</div>

---

## 💕 特别感谢
* 感谢原作者蓝点lilac及上游维护者 Jack251970。[原始项目][original] · [上游项目][upstream]
* 感谢澜芸与 KamilDev 制作图标。[澜芸][lanyun] · [KamilDev][kamil]

## 🚀 程序下载

在发布页的 **Assets** 中下载 Windows x64 版本。如果下载的是 ZIP，解压后运行 `ContextMenuManager.exe`。[GitHub Releases][releases]

程序以单文件发布，运行需要支持 .NET 10 的 Windows x64 系统和 **.NET 10 Desktop Runtime（x64）**。[微软 .NET 10 下载页][dotnet]

## ⭐ 主要功能
* 管理文件、文件夹、新建、发送到、打开方式、自定义文件格式、IE 和 Win+X 等场景的菜单项，支持备份与恢复。
* 添加自定义菜单和命令，修改名称与图标，定位关联的注册表项和文件，或删除菜单项。
* 文件类型页使用两列目录。先选一级分组，再选具体格式，右侧显示相应的菜单项。支持 DLL、源码、图片、办公文档等常见格式。
* 两列目录均可新增、编辑和删除，二级条目可修改显示名称和扩展名。
* 在主页或文件类型页输入内容，自动进入「搜索列表」，对当前标签页内的菜单项进行模糊匹配。结果保留启用开关和设置齿轮，双击结果可跳转到对应分类并保留筛选。
* 按住 `Ctrl` 点选多个菜单项，或按住 `Shift` 选择连续范围。使用列表顶部的开关批量启用或禁用所选项。支持排序的菜单项可通过拖拽手柄调整顺序。
* 通过状态栏按钮切换浅色和深色主题。主窗口先显示，随后加载首页菜单。
* 工具栏的「刷新」按钮支持左键刷新当前列表、右键重启 Windows 资源管理器。

## 🛠️ 从源码构建

在 Windows 上安装 .NET 10 SDK 和 PowerShell 7 或更新版本，在仓库根目录运行以下命令。[微软 .NET 10 下载页][dotnet]

```powershell
.\build-versioned.ps1 -Publish
```

生成的程序位于 `ContextMenuManager/bin/Publish/ContextMenuManager.exe`。脚本仅在构建成功后记录版本号，右侧三段满 16 向左进位，例如 `5.0.0.15` 的下一个版本是 `5.0.1.0`。

程序支持高 DPI 和多语言界面，欢迎贡献语言字典。

## 🖼️ 运行截图
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./Screenshot/Screenshot-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="./Screenshot/Screenshot.png">
  <img alt="运行截图" src="./Screenshot/Screenshot.png">
</picture>

## 🪧 温馨提示
* 程序通过注册表和文件管理 Windows 右键菜单。优先使用启用与禁用功能，部分菜单项可以通过系统提供的键值隐藏并恢复。

* 一些特殊菜单项（Shell 扩展、加密文件等）可能会受到其他因素影响导致不会直接显示在右键菜单中，但是按照程序使用的通用规则在此程序中仍会显示为启用，这是正常的现象。

* 每个右键管理程序禁用菜单方法可能不同，建议不要同时使用多个右键菜单管理程序。

* 通过其他程序禁用的菜单项，可能需要用原程序恢复后才会出现在列表中。

* 此程序不用于清理未卸载干净的程序，但是可以帮助你快速定位菜单项相关注册表位置和文件位置，你可以根据相关内容进行你的操作。如果你是一个电脑小白，建议只使用启用/禁用功能。

## 🏆 贡献者
感谢我们的贡献者们！

[![ContextMenuManager Contributors](https://contrib.rocks/image?repo=zixuan203344/ContextMenuManager)](https://github.com/zixuan203344/ContextMenuManager/graphs/contributors)

由 [contrib.rocks](https://contrib.rocks) 生成。

## ❤️ 捐赠

如果 ContextMenuManager 对你有帮助，可以通过微信或支付宝支持项目。

<img src="./赞赏码、捐赠码/微信.png" width="180" alt="微信赞赏码">
<img src="./赞赏码、捐赠码/支付宝.png" width="180" alt="支付宝捐赠码">

[releases]: https://github.com/zixuan203344/ContextMenuManager/releases
[issues]: https://github.com/zixuan203344/ContextMenuManager/issues
[original]: https://github.com/BluePointLilac/ContextMenuManager
[upstream]: https://github.com/Jack251970/ContextMenuManager
[lanyun]: https://github.com/LanYun2022
[kamil]: https://github.com/KamilDev
[dotnet]: https://dotnet.microsoft.com/zh-cn/download/dotnet/10.0
