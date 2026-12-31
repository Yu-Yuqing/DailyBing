<div align="center">
  <h1>DailyBing · 日景</h1>
  <p>Set the daily 4K image from Bing China as your Windows desktop wallpaper, lock screen background, or both.</p>
  <p><a href="README.md">简体中文</a> · <strong>English</strong></p>
  <p>
    <a href="https://github.com/Yu-Yuqing/DailyBing/releases/latest/download/DailyBing.exe"><strong>Download DailyBing.exe</strong></a>
    · <a href="https://github.com/Yu-Yuqing/DailyBing/releases">Release notes</a>
    · <a href="https://github.com/Yu-Yuqing/DailyBing/issues">Report an issue</a>
  </p>
  <p>Windows 10 / 11 &nbsp;·&nbsp; .NET Framework 4.8+ &nbsp;·&nbsp; Portable EXE</p>
  <img src="docs/images/dailybing.png" alt="DailyBing preview with separate desktop, lock screen, and startup controls" width="450">
</div>

## Quick start

The app interface is in Simplified Chinese. The steps below include the exact labels shown in the window.

1. Save [DailyBing.exe](https://github.com/Yu-Yuqing/DailyBing/releases/latest/download/DailyBing.exe) in a permanent location and double-click it. The first launch shows a preview and leaves your backgrounds unchanged.
2. Choose **每日更换桌面壁纸** (desktop), **每日更换锁屏壁纸** (lock screen), or both. Click **应用并启用** (apply and enable). Press `Win + L` to check the lock screen.
3. Turn on **开机自动启动** to start at sign-in. Leave **开机时静默启动** enabled to start directly in the system tray.

Closing the window keeps DailyBing running. Click its tray icon or open the EXE again to see settings. Right-click the tray icon to update now or exit. Turning off both wallpaper switches pauses updates and keeps the current backgrounds.

## Update schedule

DailyBing checks locally once a minute to decide whether an update is due. The time when your wallpaper changes depends on when Bing publishes a new image.

| Event | Behavior |
| --- | --- |
| Local date changes | The first check after midnight requests the latest image information from Bing. |
| Startup or wake from sleep | DailyBing catches up on missed updates at launch or on the next check after waking. |
| Continued use | Two hours after a successful check, the app queries Bing again. It reuses the cached image if its ID is unchanged and skips backgrounds already updated. |
| Network failure or insufficient resolution | The current backgrounds stay in place. DailyBing retries in about 15 minutes and only accepts JPEGs of at least 3840 × 2160 pixels. |
| Only one background fails to update | DailyBing keeps the successful change and retries the failed one. |

## Frequently asked questions

**Why did my lock screen stay the same?**

Open **Settings → Personalization → Lock screen** in Windows and choose **Picture** as the background. Then click **立即更新** (update now) in DailyBing. Managed devices may restrict personalization.

**Where are downloaded images and logs stored?**

Click **打开壁纸文件夹** to open the image folder. DailyBing keeps its files under `%LOCALAPPDATA%\DailyBing\` for the current Windows user.

| File or folder | Contents |
| --- | --- |
| `Wallpapers\` | The seven most recently saved images and any other images still recorded as active |
| `settings.json` | Wallpaper preferences, silent startup preference, and recent update state |
| `errors.log` | Diagnostic information written when an error occurs |

**How do I move or remove the app?**

Turn off **开机自动启动**, then right-click the tray icon and select **退出** (exit). After moving the EXE, reopen it and enable startup again. To uninstall, delete the EXE. Before deleting local data, switch to other backgrounds if you are still using the cached images.

Startup uses the current user's `DailyBing` entry under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Copying the EXE to another computer leaves your settings and downloaded images on the original PC.

## Build from source

Open Command Prompt in the project root on Windows. If the app is running from the build directory, exit it from the tray first.

```bat
build.cmd
```

The script uses the .NET Framework C# compiler included with Windows and writes `dist\DailyBing.exe`. Run `build.cmd test` to build and run the tests. They fetch a real image from Bing and simulate changes to the desktop and lock screen. Test files are written to `obj\`.

---

DailyBing is an independent project unaffiliated with Microsoft or Bing. The executable contains no wallpapers. All images belong to their respective copyright holders.
