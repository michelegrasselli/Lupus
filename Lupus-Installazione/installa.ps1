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

Get-CimInstance Win32_Process -Filter "Name='cloudflared.exe'" -ErrorAction SilentlyContinue |
  Where-Object { $_.CommandLine -and $_.CommandLine -match "localhost:$port" } |
  ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

Write-Host "Copia dei file in $dest ..."
# La cartella contiene solo il programma (partite e sessioni stanno nel browser): si sostituisce
# tutta, tranne cloudflared.exe scaricato da un'installazione precedente.
if (Test-Path $dest) {
  Get-ChildItem -Force $dest | Where-Object { $_.Name -ne 'cloudflared.exe' } | Remove-Item -Recurse -Force
}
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
function New-Link([string]$path, [string]$script, [string]$desc, [string]$extra = '') {
  $lnk = $shell.CreateShortcut($path)
  $lnk.TargetPath       = $ps
  $lnk.Arguments        = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$(Join-Path $dest $script)`" $extra".TrimEnd()
  $lnk.WorkingDirectory = $dest
  $lnk.IconLocation     = "$ico,0"
  $lnk.WindowStyle      = 7
  $lnk.Description      = $desc
  $lnk.Save()
}
foreach ($p in @((Join-Path $desktop "$name.lnk"), (Join-Path $programs "$name.lnk"))) {
  New-Link $p 'avvia.ps1' 'Avvia il server di Lupus in Tabula e apre il narratore nel browser'
}
New-Link (Join-Path $programs 'Lupus - Spegni il server.lnk') 'ferma.ps1' 'Spegne il server di Lupus in Tabula e il tunnel'

# --- Gioco online: cloudflared apre un tunnel in uscita verso Cloudflare, cosi' i telefoni entrano
#     da qualsiasi rete (4G) senza aprire porte sul router. Nessun account Cloudflare richiesto.
function Find-Cloudflared {
  $cands = @((Join-Path $dest 'cloudflared.exe'))
  $cmd = Get-Command cloudflared -ErrorAction SilentlyContinue
  if ($cmd) { $cands += $cmd.Source }
  $cands += @("${env:ProgramFiles(x86)}\cloudflared\cloudflared.exe", "$env:ProgramFiles\cloudflared\cloudflared.exe",
              "$env:LOCALAPPDATA\Microsoft\WinGet\Links\cloudflared.exe")
  foreach ($c in $cands) { if ($c -and (Test-Path $c)) { return $c } }
  return $null
}
$onlineName = "$name (online)"
$cf = Find-Cloudflared
Write-Host ''
if ($cf) {
  Write-Host "cloudflared gia' presente: $cf"
  $online = $true
} else {
  Write-Host 'Vuoi far entrare anche giocatori da fuori casa (telefoni in 4G o su altre reti)?'
  Write-Host 'Serve cloudflared di Cloudflare (circa 60 MB, gratuito, nessun account).'
  $ans = Read-Host 'Scaricarlo adesso? [S/n]'
  $online = $ans -notmatch '^[nN]'
  if ($online) {
    $cfDest = Join-Path $dest 'cloudflared.exe'
    $cfUrl  = 'https://github.com/cloudflare/cloudflared/releases/latest/download/cloudflared-windows-amd64.exe'
    Write-Host "Download di cloudflared da $cfUrl ..."
    try {
      [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
      $tmp = "$cfDest.download"
      $ProgressPreference = 'SilentlyContinue'
      Invoke-WebRequest $cfUrl -OutFile $tmp -UseBasicParsing
      $sig = Get-AuthenticodeSignature $tmp
      if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'Cloudflare') {
        Remove-Item -Force $tmp
        throw "firma digitale non valida ($($sig.Status))"
      }
      Move-Item -Force $tmp $cfDest
      $cf = $cfDest
      Write-Host 'cloudflared scaricato e verificato (firmato da Cloudflare).'
    } catch {
      Write-Warning "Download di cloudflared non riuscito: $($_.Exception.Message)"
      Write-Warning 'Il gioco funziona comunque in Wi-Fi. Per riprovare rilancia "Installa Lupus.bat".'
      $online = $false
    }
  }
}
foreach ($p in @((Join-Path $desktop "$onlineName.lnk"), (Join-Path $programs "$onlineName.lnk"))) {
  if ($online) {
    New-Link $p 'avvia.ps1' 'Avvia Lupus in Tabula con il link pubblico per giocare da qualsiasi rete' '-Online'
  } elseif (Test-Path $p) { Remove-Item -Force $p }
}

# Voce in Impostazioni > App > App installate (solo utente corrente)
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\LupusInTabula'
New-Item -Path $key -Force | Out-Null
$uninst = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $dest 'disinstalla.ps1') + '"'
Set-ItemProperty -Path $key -Name DisplayName     -Value $name
Set-ItemProperty -Path $key -Name DisplayVersion  -Value '1.2.0'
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
Write-Host "- '$name' (Desktop e Start): gioco per i telefoni sulla stessa Wi-Fi, apre http://localhost:$port"
if ($online) {
  Write-Host "- '$onlineName': accende anche il tunnel e apre il narratore sul link pubblico https://...trycloudflare.com"
}
Write-Host "Per spegnere: chiudi le finestre ridotte a icona oppure 'Lupus - Spegni il server' dal menu Start."
