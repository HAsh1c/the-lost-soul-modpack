@echo off
rem build.bat          the installer: SilentBearing_Setup.exe (build the launcher first)
rem build.bat TEST     the test build: SilentBearing_Setup_test.exe
set F=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set OUT=SilentBearing_Setup.exe
set DEF=
if "%1"=="TEST" set OUT=SilentBearing_Setup_test.exe
if "%1"=="TEST" set DEF=/define:TEST
cd /d "%~dp0"
set L=..\launcher6
if not exist "%L%" set L=..\launcher
"%F%\csc.exe" /nologo /target:winexe /optimize+ /platform:x64 /utf8output /codepage:65001 %DEF% /win32manifest:setup.manifest /win32icon:%L%\app.ico /out:%OUT% ^
  /resource:Setup.xaml,Setup.xaml /resource:agreement.txt,agreement.txt /resource:%L%\Ui.xaml,Ui.xaml /resource:%L%\SilentBearing.exe,launcher.exe ^
  /resource:%L%\camp_low.jpg,camp_low.jpg /resource:%L%\camp_high.jpg,camp_high.jpg /resource:%L%\logo.png,logo.png /resource:%L%\icon.png,icon.png ^
  /lib:"%F%\WPF" /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:"%F%\System.Xaml.dll" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll ^
  Setup.cs Test.cs %L%\View.cs %L%\Skins.cs
if errorlevel 1 exit /b 1
echo Build OK: %OUT%
