# Rimuove "Lupus in Tabula" installato per l'utente corrente.
# Toglie anche il cloudflared scaricato dall installer (non quello installato a parte).
# La regola del firewall resta: per toglierla vedi il messaggio finale (serve l amministratore).
$ErrorActionPreference = 'Stop'
$desktop  = [Environment]::GetFolderPath('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$dest = Join-Path $env:LOCALAPPDATA 'Lupus'

Get-Process Lupus.Web -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($dest, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
  $_.Kill(); $_.WaitForExit(5000) | Out-Null
}

Get-CimInstance Win32_Process -Filter "Name='cloudflared.exe'" -ErrorAction SilentlyContinue |
  Where-Object { $_.CommandLine -and $_.CommandLine -match 'localhost:5092' } |
  ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

$targets = @(
  (Join-Path $desktop 'Lupus in Tabula.lnk'),
  (Join-Path $programs 'Lupus in Tabula.lnk'),
  (Join-Path $desktop 'Lupus in Tabula (online).lnk'),
  (Join-Path $programs 'Lupus in Tabula (online).lnk'),
  (Join-Path $programs 'Lupus - Spegni il server.lnk'),
  'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LupusInTabula'
)
foreach ($t in $targets) { if (Test-Path $t) { Remove-Item -Recurse -Force $t } }

if (Test-Path $dest) {
  Set-Location $env:TEMP
  if ($PSCommandPath -and $PSCommandPath.StartsWith($dest, [StringComparison]::OrdinalIgnoreCase)) {
    # Lo script sta dentro la cartella da togliere: la rimuove un processo separato appena questo esce.
    Start-Process -WindowStyle Hidden -FilePath 'cmd.exe' -ArgumentList "/c timeout /t 2 /nobreak >nul & rd /s /q `"$dest`""
  } else {
    Remove-Item -Recurse -Force $dest
  }
}
Write-Host 'Lupus in Tabula disinstallato.'
Write-Host "Se vuoi chiudere anche la porta nel firewall (PowerShell come amministratore):"
Write-Host "  Remove-NetFirewallRule -DisplayName 'Lupus 5092'"
