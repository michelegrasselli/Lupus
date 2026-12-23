# Avvia il server di Lupus in Tabula (se non e' gia' acceso) e apre il narratore nel browser.
# Funziona sia dalla cartella installata sia dalla cartella del pacchetto (cerca l'exe in .\ o in .\app).
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dir  = if (Test-Path (Join-Path $here 'Lupus.Web.exe')) { $here } else { Join-Path $here 'app' }
$exe  = Join-Path $dir 'Lupus.Web.exe'
$port = 5092
$url  = "http://localhost:$port"
$shell = New-Object -ComObject WScript.Shell

function Test-Porta {
  $c = New-Object System.Net.Sockets.TcpClient
  try { $c.Connect('127.0.0.1', $port); return $true } catch { return $false } finally { $c.Close() }
}

if (-not (Test-Path $exe)) {
  $shell.Popup("Lupus.Web.exe non trovato in:`n$dir", 0, 'Lupus in Tabula', 16) | Out-Null
  exit 1
}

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
    $shell.Popup("Il server di Lupus non e' partito.`nForse la porta $port e' occupata da un altro programma.", 0, 'Lupus in Tabula', 48) | Out-Null
    exit 1
  }
}
Start-Process $url
