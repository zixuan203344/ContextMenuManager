**[简体中文](README.md)** | **English**

<div align="center">
    <img width="700" src="./Logo/Logo-en.png" alt="ContextMenuManager">
</div>
<h1 align="center">ContextMenuManager</h1>
<h4 align="center">A right-click context menu manager for Windows</h4>

<div align="center">

[GitHub Releases][releases] · [Changelog (Chinese)](CHANGELOG.md) · [Report an issue][issues]

</div>

---

## 💕 Thanks
* Thanks to the original author, BluePointLilac, and upstream maintainer Jack251970. [Original project][original] · [Upstream project][upstream]
* Thanks to LanYun and KamilDev for the icons. [LanYun][lanyun] · [KamilDev][kamil]

## 🚀 Download

Download the Windows x64 build under **Assets**. If you downloaded a ZIP archive, extract it and run `ContextMenuManager.exe`. [GitHub Releases][releases]

The app is published as a single executable. It requires a Windows x64 system that supports .NET 10 and the **.NET 10 Desktop Runtime (x64)**. [Microsoft .NET 10 downloads][dotnet]

## ⭐ Features
* Manage context menu entries for files, folders, New, Send to, Open with, custom file types, Internet Explorer, and Win+X. Back up and restore context menus.
* Add custom entries and commands, edit names and icons, locate associated registry keys and files, or delete entries.
* Browse file types in two columns. Select a group and then a file type to see its menu entries. Groups cover DLLs, source code, images, office documents, and other common formats.
* Add, edit, and delete groups and file types. Change a file type's display name and extension in the second column.
* Type a query on the Home or File Types tab to open Search Results and find approximate matches across the current tab. Each result keeps its enable switch and settings button. Double-click a result to jump to its category and keep the filter applied.
* Hold `Ctrl` to select individual entries or `Shift` to select a range. Use the switch at the top of the list to enable or disable the selected entries together. Use the drag handle to reorder entries that support it.
* Switch between light and dark themes from the status bar. The main window appears before the Home menu finishes loading.
* Left-click Refresh to reload the current list or right-click it to restart Windows Explorer.

## 🛠️ Build from source

On Windows, install the .NET 10 SDK and PowerShell 7 or later. Run the following command from the repository root. [Microsoft .NET 10 downloads][dotnet]

```powershell
.\build-versioned.ps1 -Publish
```

The executable is written to `ContextMenuManager/bin/Publish/ContextMenuManager.exe`. The script records the version after a successful build. Each of the last three components carries to the left at 16, so `5.0.0.15` is followed by `5.0.1.0`.

The app supports high-DPI displays and localized interfaces. Translation contributions are welcome.

## 🖼️ Screenshots
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="./Screenshot/Screenshot-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="./Screenshot/Screenshot.png">
  <img alt="ContextMenuManager running on Windows" src="./Screenshot/Screenshot.png">
</picture>

## 🪧 Notices
* The app manages Windows context menus through the registry and files. Prefer enabling or disabling entries where possible. Some entries can be hidden and restored using Windows registry settings.

* Some special menu items (Shell extensions, file encryption, etc.) may not be displayed in the context menu, but will still show as enabled within the program; this is normal.

* Different context menu manager programs may use different methods for disabling menu options. Using multiple managers at the same time is not recommended.

* Entries disabled by another manager may only appear after you restore them with that manager.

* This program is not designed to perform clean uninstalls; however, it can help you find the registry and file locations of menu items so that they can be modified. If you are not familiar with such operations, it is recommended you use the enable/disable functions only.

## 🏆 Contributors
Thanks to our amazing contributors!

[![ContextMenuManager Contributors](https://contrib.rocks/image?repo=zixuan203344/ContextMenuManager)](https://github.com/zixuan203344/ContextMenuManager/graphs/contributors)

Made with [contrib.rocks](https://contrib.rocks).

## ❤️ Donate

If ContextMenuManager is useful to you, you can support the project through WeChat Pay or Alipay.

<img src="./赞赏码、捐赠码/微信.png" width="180" alt="WeChat Pay donation QR code">
<img src="./赞赏码、捐赠码/支付宝.png" width="180" alt="Alipay donation QR code">

[releases]: https://github.com/zixuan203344/ContextMenuManager/releases
[issues]: https://github.com/zixuan203344/ContextMenuManager/issues
[original]: https://github.com/BluePointLilac/ContextMenuManager
[upstream]: https://github.com/Jack251970/ContextMenuManager
[lanyun]: https://github.com/LanYun2022
[kamil]: https://github.com/KamilDev
[dotnet]: https://dotnet.microsoft.com/en-us/download/dotnet/10.0
