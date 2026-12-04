@echo off
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 /utf8output ^
  /out:TheLostSoul_Launcher.exe ^
  /r:System.dll ^
  /r:System.Core.dll ^
  /r:System.Drawing.dll ^
  /r:System.Windows.Forms.dll ^
  /r:System.IO.Compression.dll ^
  /r:System.IO.Compression.FileSystem.dll ^
  /r:System.Web.Extensions.dll ^
  Program.cs
if %errorlevel% neq 0 (
  echo Build FAILED!
  exit /b %errorlevel%
)
echo Build OK: TheLostSoul_Launcher.exe
