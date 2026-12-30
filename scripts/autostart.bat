@echo off
powershell -NoProfile -Command "$root=Split-Path -Parent '%~dp0'; $exe=Join-Path $root 'DeadlineWidget.exe'; if (Test-Path $exe) { Set-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'DeadlineWidget' -Value ('\"' + $exe + '\"'); Write-Host 'Da bat tu khoi dong cung Windows.' } else { Write-Host 'Chua thay DeadlineWidget.exe. Hay chay scripts\build.ps1 truoc.' }"
pause
