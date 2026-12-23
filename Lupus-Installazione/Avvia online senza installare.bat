@echo off
rem Avvia Lupus in Tabula da questa cartella con il link pubblico (serve cloudflared installato)
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0avvia.ps1" -Online
