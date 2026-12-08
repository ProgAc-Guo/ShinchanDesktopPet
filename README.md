# 蜡笔小新桌宠

Windows 透明桌宠。打字时小新会敲下对应的键，屏幕上会浮现按键名称。按住时只浮现一次，松开后手抬起。回车时随机做一个动作并播放一句中文语音，退出时随机播放一句告别语。

- 鼠标左键按住角色可拖动。
- 右键菜单只有「桌宠大小」和「退出」。大小可选小、中、大。

## 下载

[下载 Windows x64 EXE](https://github.com/ProgAc-Guo/ShinchanDesktopPet/releases/latest/download/ShinchanDesktopPet-win-x64.exe)（约 6.8 MB）。适用于 Windows 11 和 Windows 10 1903 或更新版本（x64），下载后双击运行，无需另外安装运行库。

## 构建

在安装了 .NET 8 SDK 的 Windows x64 上，从仓库根目录运行下方命令。首次构建时，SDK 会按需还原 .NET Framework 4.8 引用程序集。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

生成的 `dist/ShinchanDesktopPet.exe` 使用 Windows 内置的 .NET Framework 4.8 或更新版本。图像和语音都内嵌在 EXE 里。

## 文件

- `src/` 包含透明窗口、绘制、按键处理、动作和语音播放的全部应用源码。
- `assets/frames.zip` 包含透明 PNG 动作帧、键盘图层和键位数据，可直接解压查看。
- `assets/voices/` 包含 8 句回车语音和 2 句退出语音，按文件名前缀区分用途。

## 素材来源

角色造型以用户提供的动画图为基础，部分动作参考 SHIN-EI 动画角色设定和 ORICON 动画宣传图。中文语音来自站长素材、LockChime 等音效素材及用户提供的片段。角色和素材权利归各自权利人，公开发布前请确认素材的再分发权限。
