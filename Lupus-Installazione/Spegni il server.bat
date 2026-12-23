@echo off
rem Spegne server e tunnel avviati da questa cartella
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0ferma.ps1"
