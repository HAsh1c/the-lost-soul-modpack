@echo off
rem build.bat          the launcher: SilentBearing.exe
rem build.bat TEST     the test build: SilentBearing_test.exe
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set OUT=SilentBearing.exe
set DEF=
if "%1"=="TEST" set OUT=SilentBearing_test.exe
if "%1"=="TEST" set DEF=/define:TEST
cd /d "%~dp0"
"%F%\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /utf8output /codepage:65001 %DEF% /win32manifest:app.manifest /win32icon:app.ico /out:%OUT% ^
  /resource:Ui.xaml,Ui.xaml /resource:camp_low.jpg,camp_low.jpg /resource:camp_high.jpg,camp_high.jpg /resource:logo.png,logo.png /resource:icon.png,icon.png ^
  /lib:"%F%\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:"%F%\System.Xaml.dll" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Web.Extensions.dll ^
  App.cs Warm.cs Tools.cs View.cs Sync.cs Core.cs Presets.cs Skins.cs Test.cs
if errorlevel 1 exit /b 1
echo Build OK: %OUT%
