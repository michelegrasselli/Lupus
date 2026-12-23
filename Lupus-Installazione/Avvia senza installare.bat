@echo off
rem Avvia Lupus in Tabula direttamente da questa cartella, senza installarlo
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0avvia.ps1"
