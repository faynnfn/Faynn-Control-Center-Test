param([switch]$Restore)
$ErrorActionPreference='Stop'
$root=Join-Path $env:ProgramData 'FaynnOS';New-Item -ItemType Directory -Force -Path $root | Out-Null
$log=Join-Path $root 'gaming.log';Start-Transcript -Path $log -Append | Out-Null
try {
 $backup=Join-Path $root 'gaming-backup.json'
 if($Restore){
  if(!(Test-Path $backup)){throw 'Sauvegarde absente'}
  $old=Get-Content $backup -Raw|ConvertFrom-Json
  if($old.PowerGuid){powercfg /setactive $old.PowerGuid | Out-Null}
  if($null -ne $old.GameMode){New-ItemProperty -Path 'HKCU:\Software\Microsoft\GameBar' -Name AutoGameModeEnabled -Value ([int]$old.GameMode) -PropertyType DWord -Force | Out-Null}
  Write-Output 'Plan et Game Mode precedents restaures';return
 }
 if(!(Test-Path $backup)){
  $power=(powercfg /getactivescheme | Out-String)
  $guid=[regex]::Match($power,'[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}').Value
  $game=Get-ItemProperty -Path 'HKCU:\Software\Microsoft\GameBar' -Name AutoGameModeEnabled -ErrorAction SilentlyContinue
  @{PowerGuid=$guid;GameMode=if($null -eq $game){$null}else{$game.AutoGameModeEnabled}} | ConvertTo-Json | Set-Content $backup
 }
 $dup=(powercfg /duplicatescheme SCHEME_MIN | Out-String)
 $new=[regex]::Match($dup,'[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}').Value
 if(!$new){throw 'Impossible de creer le plan FaynnOS'}
 powercfg /changename $new 'FaynnOS Gaming' 'Profil secteur, reglages reversibles' | Out-Null
 powercfg /setactive $new | Out-Null
 New-Item -Path 'HKCU:\Software\Microsoft\GameBar' -Force | Out-Null
 New-ItemProperty -Path 'HKCU:\Software\Microsoft\GameBar' -Name AutoGameModeEnabled -Value 1 -PropertyType DWord -Force | Out-Null
 $gpu=Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion,PNPDeviceID
 $gpu | ConvertTo-Json | Set-Content (Join-Path $root 'gpu.json')
 Write-Output 'FaynnOS Gaming applique. Pilotes GPU non installes automatiquement : verification constructeur necessaire.'
 Write-Output 'Defender, Windows Update, services et parametres TCP/IP conserves.'
}finally{Stop-Transcript | Out-Null}
