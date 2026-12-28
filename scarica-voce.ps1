# Scarica in Lupus.Web\voce il modello della voce del Narratore AI (circa 400 MB).
# E' Supertonic 3 di Supertone, licenza OpenRAIL-M (Lupus.Web\voce\LICENSE): troppo grande per git.
# Ogni file viene confrontato con la sua impronta SHA-256; quelli gia' a posto non si riscaricano.
$ErrorActionPreference = 'Stop'
$dest = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'Lupus.Web\voce'
$base = 'https://huggingface.co/Supertone/supertonic-3/resolve/main'
$files = @(
  @('LICENSE', '0d944a9110fed9a9602d60e0423a272903e7bd21ab060490774efc77c2275e9f'),
  @('onnx/duration_predictor.onnx', 'c3eb91414d5ff8a7a239b7fe9e34e7e2bf8a8140d8375ffb14718b1c639325db'),
  @('onnx/text_encoder.onnx', 'c7befd5ea8c3119769e8a6c1486c4edc6a3bc8365c67621c881bbb774b9902ff'),
  @('onnx/tts.json', '42078d3aef1cd43ab43021f3c54f47d2d75ceb4e75f627f118890128b06a0d09'),
  @('onnx/unicode_indexer.json', '9bf7346e43883a81f8645c81224f786d43c5b57f3641f6e7671a7d6c493cb24f'),
  @('onnx/vector_estimator.onnx', '883ac868ea0275ef0e991524dc64f16b3c0376efd7c320af6b53f5b780d7c61c'),
  @('onnx/vocoder.onnx', '085de76dd8e8d5836d6ca66826601f615939218f90e519f70ee8a36ed2a4c4ba'),
  @('voice_styles/M5.json', 'dd22b92740314321f8ae11c5e87f8dd60d060f15dd3a632b5adf77f471f77af2')
)
New-Item -ItemType Directory -Force $dest | Out-Null
foreach ($f in $files) {
  $path = Join-Path $dest (Split-Path -Leaf $f[0])
  if ((Test-Path $path) -and (Get-FileHash $path).Hash -eq $f[1]) { continue }
  Write-Host "Download di $($f[0]) ..."
  & curl.exe -sSfL --retry 3 -o "$path.tmp" "$base/$($f[0])"
  if ($LASTEXITCODE -ne 0) { throw "Download non riuscito: $($f[0])" }
  if ((Get-FileHash "$path.tmp").Hash -ne $f[1]) {
    Remove-Item -Force "$path.tmp"
    throw "File diverso da quello atteso: $($f[0])"
  }
  Move-Item -Force "$path.tmp" $path
}
Write-Host "Voce del narratore pronta in: $dest"
