@echo off
rem Spegne il server avviato con "Avvia senza installare"
powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "%~dp0ferma.ps1"
