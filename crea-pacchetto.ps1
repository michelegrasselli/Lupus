# Lupus in Tabula - rigenera l'icona e aggiorna la cartella "Lupus-Installazione"
# con tutto cio' che serve per installare il gioco su un altro PC (senza .NET installato).
# Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File .\crea-pacchetto.ps1 [-SoloIcone]
param([switch]$SoloIcone)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$pkg  = Join-Path $root 'Lupus-Installazione'
$app  = Join-Path $pkg 'app'

# --- icona: cielo notturno blu con luna crescente e stelle (stile a fumetti del villaggio di notte)
function New-IconBitmap([int]$size) {
  $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
  $g.Clear([System.Drawing.Color]::Transparent)
  $s = $size / 256.0
  $rect = New-Object System.Drawing.RectangleF ([single](6 * $s)), ([single](6 * $s)), ([single](244 * $s)), ([single](244 * $s))
  $sky = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, `
    ([System.Drawing.Color]::FromArgb(255, 22, 32, 58)), ([System.Drawing.Color]::FromArgb(255, 58, 98, 142)), 60.0
  $g.FillEllipse($sky, $rect)
  $ring = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 36, 24, 18)), ([single][Math]::Max(12 * $s, 1.0))
  $g.DrawEllipse($ring, $rect)
  # luna crescente: disco chiaro meno un disco spostato
  $moon = New-Object System.Drawing.Drawing2D.GraphicsPath
  $moon.AddEllipse([single](58 * $s), [single](50 * $s), [single](130 * $s), [single](130 * $s))
  $cut = New-Object System.Drawing.Drawing2D.GraphicsPath
  $cut.AddEllipse([single](98 * $s), [single](30 * $s), [single](130 * $s), [single](130 * $s))
  $region = New-Object System.Drawing.Region $moon
  $region.Exclude($cut)
  $g.FillRegion((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 246, 182, 60))), $region)
  if ($size -gt 24) {
    $star = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 244, 214))
    foreach ($st in @(@(178, 150, 11), @(196, 96, 7), @(150, 196, 8), @(84, 196, 6))) {
      $r = $st[2] * $s
      $g.FillEllipse($star, [single]($st[0] * $s - $r), [single]($st[1] * $s - $r), [single](2 * $r), [single](2 * $r))
    }
  }
  $g.Dispose()
  return $bmp
}
function Get-PngBytes([int]$size) {
  $bmp = New-IconBitmap $size
  $ms = New-Object System.IO.MemoryStream
  $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  return ,$ms.ToArray()
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @(); foreach ($sz in $sizes) { $pngs += ,(Get-PngBytes $sz) }
$ms = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ms
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $sz = $sizes[$i]; $len = $pngs[$i].Length
  $dim = if ($sz -ge 256) { 0 } else { $sz }
  $bw.Write([byte]$dim); $bw.Write([byte]$dim); $bw.Write([byte]0); $bw.Write([byte]0)
  $bw.Write([UInt16]1); $bw.Write([UInt16]32); $bw.Write([UInt32]$len); $bw.Write([UInt32]$offset)
  $offset += $len
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $pkg 'lupus.ico'), $ms.ToArray())
$bw.Dispose()
Write-Host 'Icona rigenerata: Lupus-Installazione\lupus.ico'
if ($SoloIcone) { return }

# --- test del motore prima di impacchettare
& dotnet run --project (Join-Path $root 'Lupus.Core.Tests\Lupus.Core.Tests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Test del motore falliti: pacchetto non aggiornato.' }

# --- voce del narratore: si scarica solo se manca
& (Join-Path $root 'scarica-voce.ps1')

# --- publish self-contained: il PC di destinazione non ha bisogno di .NET
# (lo script cancella e ricrea SOLO la cartella generata "app" del pacchetto)
if (Test-Path $app) { Remove-Item -Recurse -Force $app }
& dotnet publish (Join-Path $root 'Lupus.Web\Lupus.Web.csproj') -c Release -r win-x64 --self-contained true `
  -p:DebugType=None -p:GenerateDocumentationFile=false -o $app -nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish non riuscito.' }
Copy-Item (Join-Path $pkg 'lupus.ico') $app
# ONNX Runtime usa le librerie Visual C++, che su un PC nuovo possono mancare: si affiancano all'exe.
foreach ($dll in 'msvcp140.dll', 'msvcp140_1.dll', 'vcruntime140.dll', 'vcruntime140_1.dll') {
  Copy-Item (Join-Path $env:WINDIR "System32\$dll") $app
}
$mb = [Math]::Round(((Get-ChildItem -Recurse -File $app | Measure-Object Length -Sum).Sum / 1MB), 0)
Write-Host "Pacchetto aggiornato in: $pkg  (app: $mb MB)"
