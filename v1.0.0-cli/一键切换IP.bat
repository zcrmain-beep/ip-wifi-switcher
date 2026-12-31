@echo off
chcp 65001 >nul
title IP + WiFi Switch (CLI)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ip-switch.ps1"
