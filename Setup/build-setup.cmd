@echo off
rem Builds Light8-Setup.exe.
rem 1. Put the program files (the contents of the program folder) in a zip named payload.zip in this folder.
rem 2. Run this file. The result is Light8-Setup.exe in this folder.
cd /d "%~dp0"
if not exist payload.zip (echo payload.zip is missing & exit /b 1)
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x86 /optimize+ /out:Light8-Setup.exe ^
  /win32icon:setup.ico /resource:payload.zip,payload.zip ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
  Setup.cs AssemblyInfo.cs
