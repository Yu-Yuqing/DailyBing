<div align="center">
  <h1>日景 · DailyBing</h1>
  <p>每天将 Bing 中国区的 4K 图片设为你的 Windows 桌面或锁屏壁纸。</p>
  <p><strong>简体中文</strong> · <a href="README.en.md">English</a></p>
  <p>
    <a href="https://github.com/Yu-Yuqing/DailyBing/releases/latest/download/DailyBing.exe"><strong>下载 DailyBing.exe</strong></a>
    · <a href="https://github.com/Yu-Yuqing/DailyBing/releases">版本记录</a>
    · <a href="https://github.com/Yu-Yuqing/DailyBing/issues">反馈问题</a>
  </p>
  <p>Windows 10 / 11 &nbsp;·&nbsp; .NET Framework 4.8+ &nbsp;·&nbsp; 单文件免安装</p>
  <img src="docs/images/dailybing.png" alt="日景主界面，展示今日壁纸预览、桌面与锁屏开关以及启动选项" width="450">
</div>

## 快速开始

1. 将 [DailyBing.exe](https://github.com/Yu-Yuqing/DailyBing/releases/latest/download/DailyBing.exe) 保存到固定位置，双击运行。首次打开只显示预览。
2. 选择 **每日更换桌面壁纸**、**每日更换锁屏壁纸** 或同时开启两项，点击 **应用并启用**。按 `Win + L` 可以查看锁屏效果。
3. 如需每次登录时自动运行，打开 **开机自动启动**。默认勾选的 **开机时静默启动** 会让程序直接进入系统托盘。

关闭窗口后，日景会继续在托盘运行。单击托盘图标或再次双击 EXE 可打开设置，右键托盘图标可立即更新或退出。关闭两个壁纸开关可暂停更换，已应用的壁纸会保留。

## 何时更换壁纸

程序运行时每分钟在本地检查一次是否需要更新。实际更换时间取决于 Bing 发布新图片的时间。

| 情况 | 程序行为 |
| --- | --- |
| 本地日期变化 | 在午夜后的首次检查中向 Bing 查询新图。 |
| 启动或从睡眠恢复 | 如果错过了更新，在启动时或恢复后的下一次检查中补查。 |
| 当天继续运行 | 距上次成功查询满 2 小时后复查。图片编号相同时复用缓存，已成功应用的目标不会重复更换。 |
| 网络异常或图片不足 4K | 保留原壁纸，约 15 分钟后重试。只接受至少 3840 × 2160 的 JPEG。 |
| 仅一项应用失败 | 保留另一项的成功结果，自动重试失败的项目。 |

## 常见问题

**锁屏没有变化怎么办？**

打开 Windows **设置 → 个性化 → 锁屏界面**，将背景设为 **图片**，再回到日景点击 **立即更新**。组织管理的设备可能限制个性化设置。

**在哪里查看下载的图片和日志？**

点击 **打开壁纸文件夹** 查看图片。程序将配置、缓存和错误日志保存在当前用户的 `%LOCALAPPDATA%\DailyBing\` 目录中。

| 文件或目录 | 内容 |
| --- | --- |
| `Wallpapers\` | 最近保存的 7 张图片，以及仍被程序记录为当前壁纸的图片 |
| `settings.json` | 壁纸选项、静默启动偏好和最近更新记录 |
| `errors.log` | 出错时生成的诊断信息 |

**如何移动或卸载？**

先关闭 **开机自动启动**，再右键托盘图标选择 **退出**。移动 EXE 后可从新位置重新开启自启动。若要卸载，删除 EXE 即可。清除本地数据前建议先换掉正在使用的壁纸。

开机启动仅在当前用户的 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下注册 `DailyBing`，设置和图片不会随 EXE 复制到其他电脑。

## 从源码构建

在 Windows 的命令提示符中进入项目根目录。若正在运行构建目录中的程序，请先从托盘退出。

```bat
build.cmd
```

构建脚本使用系统自带的 .NET Framework C# 编译器，输出为 `dist\DailyBing.exe`。执行 `build.cmd test` 可构建并运行测试。测试会连接 Bing 验证图片，模拟桌面与锁屏写入，临时文件保存在 `obj\`。

---

日景是独立开发的工具，与 Microsoft 或 Bing 无隶属关系。程序不内置壁纸，图片版权归各自权利人所有。
