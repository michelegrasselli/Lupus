# Installa "Lupus in Tabula" per l'utente corrente.
# - copia il gioco in %LOCALAPPDATA%\Lupus (non serve .NET: il runtime e' incluso)
# - crea i collegamenti "Lupus in Tabula" sul Desktop e nel menu Start, piu' "Lupus - Spegni il server"
# - registra la voce in "App installate" di Windows, da cui si puo' anche disinstallare
# - se manca, propone di aprire la porta 5092 nel firewall (rete privata) per i telefoni in Wi-Fi:
#   e' l'unico passaggio che chiede i permessi di amministratore
$ErrorActionPreference = 'Stop'
$name = 'Lupus in Tabula'
$port = 5092
$rule = 'Lupus 5092'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $here 'app'
$dest = Join-Path $env:LOCALAPPDATA 'Lupus'

if (-not (Test-Path (Join-Path $src 'Lupus.Web.exe'))) {
  throw "Cartella 'app' non trovata accanto a questo script: $src"
}

# Spegne il server se e' acceso da questa installazione (serve per sostituire i file)
Get-Process Lupus.Web -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($dest, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
  Write-Host 'Spengo il server di Lupus acceso...'
  $_.Kill(); $_.WaitForExit(5000) | Out-Null
}

Write-Host "Copia dei file in $dest ..."
# La cartella contiene solo il programma (partite e sessioni stanno nel browser): si sostituisce tutta.
if (Test-Path $dest) { Remove-Item -Recurse -Force $dest }
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item -Recurse (Join-Path $src '*') $dest
foreach ($f in 'avvia.ps1', 'ferma.ps1', 'disinstalla.ps1', 'LEGGIMI.txt') {
  Copy-Item (Join-Path $here $f) (Join-Path $dest $f) -Force
}

$ico  = Join-Path $dest 'lupus.ico'
$ps   = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$desktop  = [Environment]::GetFolderPath('Desktop')
$programs = [Environment]::GetFolderPath('Programs')
$shell = New-Object -ComObject WScript.Shell
function New-Link([string]$path, [string]$script, [string]$desc) {
  $lnk = $shell.CreateShortcut($path)
  $lnk.TargetPath       = $ps
  $lnk.Arguments        = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$(Join-Path $dest $script)`""
  $lnk.WorkingDirectory = $dest
  $lnk.IconLocation     = "$ico,0"
  $lnk.WindowStyle      = 7
  $lnk.Description      = $desc
  $lnk.Save()
}
foreach ($p in @((Join-Path $desktop "$name.lnk"), (Join-Path $programs "$name.lnk"))) {
  New-Link $p 'avvia.ps1' 'Avvia il server di Lupus in Tabula e apre il narratore nel browser'
}
New-Link (Join-Path $programs 'Lupus - Spegni il server.lnk') 'ferma.ps1' 'Spegne il server di Lupus in Tabula'

# Voce in Impostazioni > App > App installate (solo utente corrente)
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LupusInTabula'
New-Item -Path $key -Force | Out-Null
$uninst = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $dest 'disinstalla.ps1') + '"'
Set-ItemProperty -Path $key -Name DisplayName     -Value $name
Set-ItemProperty -Path $key -Name DisplayVersion  -Value '1.0.0'
Set-ItemProperty -Path $key -Name Publisher       -Value 'Michele Grasselli'
Set-ItemProperty -Path $key -Name DisplayIcon     -Value $ico
Set-ItemProperty -Path $key -Name InstallLocation -Value $dest
Set-ItemProperty -Path $key -Name UninstallString -Value $uninst
Set-ItemProperty -Path $key -Name NoModify -Value 1 -Type DWord
Set-ItemProperty -Path $key -Name NoRepair -Value 1 -Type DWord

# Porta nel firewall per i telefoni sulla stessa Wi-Fi (con il tunnel Cloudflare non serve)
$hasRule = $false
try { $hasRule = [bool](Get-NetFirewallRule -DisplayName $rule -ErrorAction Stop) } catch { }
if ($hasRule) {
  Write-Host "Regola firewall '$rule' gia' presente."
} else {
  Write-Host ''
  Write-Host "Per far entrare i telefoni dalla Wi-Fi serve aprire la porta $port nel firewall (rete privata)."
  $ans = Read-Host 'Aprirla adesso? Windows chiedera'' i permessi di amministratore [S/n]'
  if ($ans -notmatch '^[nN]') {
    $cmd = "New-NetFirewallRule -DisplayName '$rule' -Direction Inbound -Protocol TCP -LocalPort $port -Action Allow -Profile Private | Out-Null"
    try {
      Start-Process $ps -Verb RunAs -Wait -ArgumentList "-NoProfile -Command $cmd"
      Write-Host "Porta $port aperta."
    } catch {
      Write-Warning "Porta non aperta (permesso negato). Puoi farlo dopo: vedi LEGGIMI.txt"
    }
  }
}

Write-Host ''
Write-Host "Installazione di $name completata in $dest"
Write-Host "Avvialo dal collegamento '$name' sul Desktop o dal menu Start:"
Write-Host "si accende il server (finestra ridotta a icona) e si apre http://localhost:$port"
Write-Host "Per spegnerlo chiudi quella finestra oppure usa 'Lupus - Spegni il server' dal menu Start."
