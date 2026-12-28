# Avvia il server di Lupus in Tabula (se non e' gia' acceso) e apre il narratore nel browser.
#   -Online     accende anche un tunnel Cloudflare (quick tunnel) e apre il narratore sull'indirizzo
#               pubblico https://....trycloudflare.com: la lobby dara' ai telefoni il link che funziona
#               da qualsiasi rete (4G compreso). L'indirizzo cambia a ogni nuova accensione del tunnel.
#   -NoBrowser  non apre il browser (utile per le prove); scrive l'indirizzo sulla console.
# Funziona sia dalla cartella installata sia dalla cartella del pacchetto (cerca l'exe in .\ o in .\app).
param([switch]$Online, [switch]$NoBrowser)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dir  = if (Test-Path (Join-Path $here 'Lupus.Web.exe')) { $here } else { Join-Path $here 'app' }
$exe  = Join-Path $dir 'Lupus.Web.exe'
$port = 5092
$url  = "http://localhost:$port"
$log  = Join-Path $env:TEMP 'lupus-tunnel.log'
$shell = New-Object -ComObject WScript.Shell

function Show-Msg([string]$text, [int]$icon) {
  if ($NoBrowser) { Write-Host $text } else { $shell.Popup($text, 0, 'Lupus in Tabula', $icon) | Out-Null }
}
function Test-Porta {
  $c = New-Object System.Net.Sockets.TcpClient
  try { $c.Connect('127.0.0.1', $port); return $true } catch { return $false } finally { $c.Close() }
}
function Find-Cloudflared {
  $cands = @((Join-Path $here 'cloudflared.exe'), (Join-Path $dir 'cloudflared.exe'))
  $cmd = Get-Command cloudflared -ErrorAction SilentlyContinue
  if ($cmd) { $cands += $cmd.Source }
  $cands += @("${env:ProgramFiles(x86)}\cloudflared\cloudflared.exe", "$env:ProgramFiles\cloudflared\cloudflared.exe",
              "$env:LOCALAPPDATA\Microsoft\WinGet\Links\cloudflared.exe")
  foreach ($c in $cands) { if ($c -and (Test-Path $c)) { return $c } }
  return $null
}
function Get-TunnelUrl {
  if (-not (Test-Path $log)) { return $null }
  $m = Select-String -Path $log -Pattern 'https://[a-z0-9-]+\.trycloudflare\.com' -AllMatches -ErrorAction SilentlyContinue |
       Select-Object -Last 1
  if ($m) { return $m.Matches[-1].Value } else { return $null }
}
function Get-TunnelProcess {
  Get-CimInstance Win32_Process -Filter "Name='cloudflared.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -and $_.CommandLine -match "localhost:$port" }
}

if (-not (Test-Path $exe)) { Show-Msg "Lupus.Web.exe non trovato in:`n$dir" 16; exit 1 }

# --- server
if (-not (Test-Porta)) {
  # Finestra del server ridotta a icona: chiuderla spegne il gioco.
  $proc = Start-Process -FilePath $exe -WorkingDirectory $dir -WindowStyle Minimized -PassThru
  $ok = $false
  for ($i = 0; $i -lt 60; $i++) {
    Start-Sleep -Milliseconds 500
    if (Test-Porta) { $ok = $true; break }
    if ($proc.HasExited) { break }
  }
  if (-not $ok) {
    Show-Msg "Il server di Lupus non e' partito.`nForse la porta $port e' occupata da un altro programma." 48
    exit 1
  }
}

# --- tunnel (solo con -Online)
if ($Online) {
  $cf = Find-Cloudflared
  if (-not $cf) {
    Show-Msg ("cloudflared non e' installato: il gioco e' acceso solo per la rete locale.`n" +
              "Rilancia 'Installa Lupus.bat' e rispondi S alla domanda sul gioco online.") 48
    $public = $null
  } else {
    $public = $null
    if (Get-TunnelProcess) { $public = Get-TunnelUrl }
    if (-not $public) {
      Get-TunnelProcess | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
      if (Test-Path $log) { Remove-Item -Force $log }
      # Finestra del tunnel ridotta a icona: chiuderla spegne solo l'accesso da fuori casa.
      Start-Process -FilePath $cf -WindowStyle Minimized `
        -ArgumentList @('tunnel', '--no-autoupdate', '--loglevel', 'info', '--logfile', "`"$log`"", '--url', $url) | Out-Null
      for ($i = 0; $i -lt 90 -and -not $public; $i++) { Start-Sleep -Milliseconds 500; $public = Get-TunnelUrl }
    }
    $reachable = $false
    if ($public) {
      # Il nome appena creato impiega qualche secondo a esistere: si aspetta che il tunnel sia
      # registrato prima di cercarlo, altrimenti il "nome inesistente" resta in cache dei DNS.
      for ($i = 0; $i -lt 40; $i++) {
        if (Select-String -Path $log -Pattern 'Registered tunnel connection' -Quiet) { break }
        Start-Sleep -Milliseconds 500
      }
      Start-Sleep 5
      for ($i = 0; $i -lt 12 -and -not $reachable; $i++) {
        try { Invoke-WebRequest $public -UseBasicParsing -TimeoutSec 5 | Out-Null; $reachable = $true } catch { Start-Sleep 5 }
      }
    }
    if ($reachable) { $url = $public }
    elseif ($public) {
      Show-Msg ("Il link pubblico non risponde ancora:`n$public`n`nApro il gioco in rete locale. Il tunnel resta acceso: " +
                "fra qualche minuto prova ad aprire quel link dal browser del PC, la lobby mostrera' il link per i telefoni in 4G.`n" +
                "Se non risponde mai, il servizio gratuito di Cloudflare e' momentaneamente fuori uso.") 48
    }
    else { Show-Msg "Il tunnel Cloudflare non e' partito: apro il gioco solo in rete locale.`nControlla la connessione a internet." 48 }
  }
}

if ($NoBrowser) { Write-Host "Narratore: $url"; return }
# Si preferisce Edge: e' l'unico browser con le voci italiane naturali per il Narratore AI.
# Se manca si usa il browser predefinito.
try { Start-Process msedge.exe -ArgumentList $url } catch { Start-Process $url }
