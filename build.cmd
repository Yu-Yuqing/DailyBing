@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
set "md=%SystemRoot%\System32\WinMetadata"
set "refs=/r:System.Net.Http.dll,System.Web.Extensions.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll /r:Windows.Foundation.winmd,Windows.Storage.winmd,Windows.System.winmd /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll"
if not exist dist mkdir dist
if not exist obj mkdir obj
"%fx%\csc.exe" /nologo /out:obj\Icon.exe src\Icon.cs || exit /b 1
obj\Icon.exe || exit /b 1
set "options=/nologo /codepage:65001 /platform:anycpu /optimize+ /win32manifest:src\app.manifest /win32icon:obj\App.ico /resource:src\Main.xaml,Main.xaml"
set "sources=src\Windows.cs src\Wallpaper.cs src\App.cs"
"%fx%\csc.exe" %options% /lib:"%fx%\WPF" /lib:"%md%" %refs% /target:winexe /out:dist\DailyBing.exe %sources% || exit /b 1
if /i not "%1"=="test" exit /b 0
"%fx%\csc.exe" %options% /lib:"%fx%\WPF" /lib:"%md%" %refs% /target:exe /main:DailyBing.Tests /out:obj\Tests.exe %sources% tests\Tests.cs || exit /b 1
obj\Tests.exe
exit /b %errorlevel%
