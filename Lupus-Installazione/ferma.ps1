# Spegne il server di Lupus in Tabula avviato da questa cartella (le stanze aperte si chiudono).
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dir  = if (Test-Path (Join-Path $here 'Lupus.Web.exe')) { $here } else { Join-Path $here 'app' }
$n = 0
Get-Process Lupus.Web -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($dir, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object {
  $_.Kill(); $_.WaitForExit(5000) | Out-Null; $n++
}
$shell = New-Object -ComObject WScript.Shell
$msg = if ($n) { 'Server di Lupus spento.' } else { 'Il server di Lupus non era acceso.' }
$shell.Popup($msg, 4, 'Lupus in Tabula', 64) | Out-Null
