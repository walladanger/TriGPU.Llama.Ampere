@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -File ".\desktop\Create-Desktop-Shortcut.ps1" -GuiExe ".\desktop\bin\Release\net8.0-windows\llamAmpere.exe" -TerminalExe ".\desktop-cli\bin\Release\net8.0\llamAmpere.Cli.exe"
if errorlevel 1 pause