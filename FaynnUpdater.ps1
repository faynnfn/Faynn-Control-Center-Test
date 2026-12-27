param([Parameter(Mandatory=$true)][string]$Archive,[Parameter(Mandatory=$true)][string]$Target,[Parameter(Mandatory=$true)][int]$ProcessId)
$ErrorActionPreference='Stop'
try { Wait-Process -Id $ProcessId -Timeout 90 -ErrorAction SilentlyContinue } catch {}
$stage=Join-Path $env:TEMP ('FaynnStage-'+[guid]::NewGuid().ToString('N'))
$backup=Join-Path $env:TEMP ('FaynnBackup-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage,$backup -Force | Out-Null
try {
 Expand-Archive -LiteralPath $Archive -DestinationPath $stage -Force
 $files=Get-ChildItem -LiteralPath $stage -File -Recurse
 if(-not ($files | Where-Object Name -eq 'ControlCenter.exe')) { throw 'ControlCenter.exe absent de la mise a jour' }
 foreach($f in $files){$rel=$f.FullName.Substring($stage.Length).TrimStart('\');$dst=Join-Path $Target $rel;$old=Join-Path $backup $rel;New-Item -ItemType Directory -Force -Path (Split-Path $old) | Out-Null;if(Test-Path -LiteralPath $dst){Copy-Item -LiteralPath $dst -Destination $old -Force}}
 try {
  foreach($f in $files){$rel=$f.FullName.Substring($stage.Length).TrimStart('\');$dst=Join-Path $Target $rel;New-Item -ItemType Directory -Force -Path (Split-Path $dst) | Out-Null;Copy-Item -LiteralPath $f.FullName -Destination $dst -Force}
 } catch {
  Get-ChildItem -LiteralPath $backup -File -Recurse | ForEach-Object {$rel=$_.FullName.Substring($backup.Length).TrimStart('\');Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $Target $rel) -Force};throw
 }
 Start-Process -FilePath (Join-Path $Target 'ControlCenter.exe')
} catch { Add-Content -Path (Join-Path $env:TEMP 'FaynnUpdater-error.log') -Value $_.Exception.Message }
finally {Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue}
