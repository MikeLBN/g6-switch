@echo off
rem Builds G6Switch.exe with the C# compiler that comes with Windows
rem (.NET Framework 4.x). Nothing else needs to be installed.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Could not find csc.exe from .NET Framework 4.
  exit /b 1
)
if not exist out mkdir out

"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:out\G6Switch.exe /win32icon:src\G6Switch.ico ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  src\App.cs src\Hid.cs src\Protocol.cs src\Volume.cs src\TrayWheel.cs src\DropDeck.cs src\Version.cs
if errorlevel 1 exit /b 1

"%CSC%" /nologo /codepage:65001 /target:exe /out:out\ProtocolTests.exe ^
  tests\ProtocolTests.cs src\Protocol.cs src\Volume.cs src\DropDeck.cs
if errorlevel 1 exit /b 1

echo Built out\G6Switch.exe
