@echo off
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /utf8output ^
  /win32manifest:app.manifest ^
  /win32icon:app.ico ^
  /resource:launcher_bg.jpg,TLS.bg.jpg ^
  /resource:launcher_logo.png,TLS.logo.png ^
  /resource:launcher_icon.png,TLS.icon.png ^
  /out:TheLostSoul.exe ^
  /r:System.dll ^
  /r:System.Core.dll ^
  /r:System.Drawing.dll ^
  /r:System.Windows.Forms.dll ^
  /r:System.IO.Compression.dll ^
  /r:System.IO.Compression.FileSystem.dll ^
  /r:System.Web.Extensions.dll ^
  Program.cs UI.cs Skin3D.cs PerformancePresets.cs LauncherTerminalAndTools.cs
if %errorlevel% neq 0 (
  echo Build FAILED!
  exit /b %errorlevel%
)
echo Build OK: TheLostSoul.exe
