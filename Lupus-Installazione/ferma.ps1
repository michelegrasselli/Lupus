# Spegne il server di Lupus in Tabula avviato da questa cartella e il suo tunnel Cloudflare
# (le stanze aperte si chiudono). -Silenzioso: nessun messaggio a fine operazione.
param([switch]$Silenzioso)
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dir  = if (Test-Path (Join-Path $here 'Lupus.Web.exe')) { $here } else { Join-Path $here 'app' }
$n = 0
Get-Process Lupus.Web -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($dir, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
  $_.Kill(); $_.WaitForExit(5000) | Out-Null; $n++
}
# Solo i tunnel aperti da Lupus (quick tunnel verso localhost:5092), non altri tunnel della macchina
Get-CimInstance Win32_Process -Filter "Name='cloudflared.exe'" -ErrorAction SilentlyContinue |
  Where-Object { $_.CommandLine -and $_.CommandLine -match 'localhost:5092' } |
  ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue; $n++ }
if (-not $Silenzioso) {
  $shell = New-Object -ComObject WScript.Shell
  $msg = if ($n) { 'Lupus spento (server e tunnel).' } else { 'Lupus non era acceso.' }
  $shell.Popup($msg, 4, 'Lupus in Tabula', 64) | Out-Null
}
