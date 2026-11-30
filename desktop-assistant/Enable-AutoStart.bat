@echo off
title Enable ZenWrite WhatsApp Wand on Windows Startup
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "ZenWriteWhatsAppWand" /t REG_SZ /d "\"%~dp0ZenWrite-WhatsApp-Wand.exe\"" /f
echo.
echo [SUCCESS] ZenWrite WhatsApp Desktop Wand will now start automatically with Windows!
pause
