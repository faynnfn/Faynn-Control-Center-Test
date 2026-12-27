param([ValidateSet('network','rss','tcp','power','services','startup','devices','restore','cleanup','keyboard')][string]$Action)
$ErrorActionPreference='Stop'
try {
 switch($Action){
  'network' {
 $adapters=@(Get-NetAdapter -Physical | Where-Object Status -eq 'Up')
 $adapters | Format-Table Name,Status,LinkSpeed -AutoSize
 Get-NetAdapterPowerManagement | Format-Table Name,AllowComputerToTurnOffDevice,WakeOnMagicPacket -AutoSize
 $name=Read-Host 'Nom exact de la carte a modifier (vide = annuler)'
 if($name){
  $adapter=$adapters | Where-Object Name -eq $name | Select-Object -First 1
  if(-not $adapter){throw 'Carte introuvable ou inactive'}
  $before=Get-NetAdapterPowerManagement -Name $name -ErrorAction Stop
  $dir=Join-Path $env:ProgramData 'FaynnOS'; New-Item -ItemType Directory -Force -Path $dir | Out-Null
  $before | Select-Object Name,AllowComputerToTurnOffDevice,WakeOnMagicPacket | ConvertTo-Json | Set-Content (Join-Path $dir 'network-power-backup.json')
  $ok=Read-Host 'Desactiver la mise en veille de cette carte ? (O/N)'
  if($ok -eq 'O'){
   Set-NetAdapterPowerManagement -Name $name -AllowComputerToTurnOffDevice Disabled -ErrorAction Stop
   Get-NetAdapterPowerManagement -Name $name | Format-List Name,AllowComputerToTurnOffDevice
  }
 }
 }
 'rss' { Get-NetAdapterRss | Format-List Name,Enabled,NumberOfReceiveQueues; Write-Host 'Activer RSS sur une carte compatible :'; $n=Read-Host 'Nom exact de la carte (vide = aucune modification)'; if($n){Enable-NetAdapterRss -Name $n -Confirm} }
 'tcp' { netsh int tcp show global; Get-NetTCPSetting | Select-Object SettingName,AutoTuningLevelLocal,CongestionProvider | Format-Table }
 'power' { $old=(powercfg /getactivescheme); $old | Out-File "$env:LOCALAPPDATA\FaynnOS-power-backup.txt"; powercfg /duplicatescheme SCHEME_MIN | Out-Null; $schemes=powercfg /list; $guid=[regex]::Matches($schemes,'[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}') | Select-Object -Last 1 -ExpandProperty Value; if($guid){powercfg /changename $guid 'FaynnOS Gaming'; powercfg /setactive $guid; powercfg /change monitor-timeout-ac 0; powercfg /change standby-timeout-ac 0; Write-Host 'Profil FaynnOS Gaming active.'} }
 'restore' { $p="$env:LOCALAPPDATA\FaynnOS-power-backup.txt"; if(Test-Path $p){$s=Get-Content $p -Raw; $m=[regex]::Match($s,'[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}'); if($m.Success){powercfg /setactive $m.Value; Write-Host 'Ancien profil restaure.'}}else{Write-Host 'Aucune sauvegarde.'} }
 'services' {
 $blocked=@('RpcSs','DcomLaunch','RpcEptMapper','WinDefend','wuauserv','BFE','MpsSvc','EventLog','PlugPlay','Power','Dhcp','Dnscache','LanmanWorkstation','NlaSvc','Winmgmt','Schedule','CryptSvc','SamSs','LSM','ProfSvc')
 Get-Service | Sort-Object DisplayName | Select-Object Name,DisplayName,Status,StartType | Format-Table -AutoSize
 $name=Read-Host 'Nom technique exact du service (vide = annuler)'
 if($name){
  $svc=Get-Service -Name $name -ErrorAction Stop
  if($svc.Name -in $blocked){throw 'Service essentiel protege par FaynnOS'}
  $choice=Read-Host 'Action: start / stop / restart / automatic / manual / disabled / cancel'
  if($choice -notin @('start','stop','restart','automatic','manual','disabled')){return}
  $confirm=Read-Host "Confirmer $choice sur $($svc.Name) ? (O/N)"
  if($confirm -ne 'O'){return}
  $dir=Join-Path $env:ProgramData 'FaynnOS'; New-Item -ItemType Directory -Force -Path $dir | Out-Null
  [pscustomobject]@{Time=(Get-Date).ToString('o');Name=$svc.Name;PreviousStatus=$svc.Status.ToString();PreviousStartType=$svc.StartType.ToString();Action=$choice} | ConvertTo-Json -Compress | Add-Content (Join-Path $dir 'service-changes.jsonl')
  switch($choice){
   'start' {Start-Service -Name $svc.Name -ErrorAction Stop}
   'stop' {Stop-Service -Name $svc.Name -ErrorAction Stop}
   'restart' {Restart-Service -Name $svc.Name -ErrorAction Stop}
   'automatic' {Set-Service -Name $svc.Name -StartupType Automatic -ErrorAction Stop}
   'manual' {Set-Service -Name $svc.Name -StartupType Manual -ErrorAction Stop}
   'disabled' {Set-Service -Name $svc.Name -StartupType Disabled -ErrorAction Stop}
  }
  Get-Service -Name $svc.Name | Format-List Name,Status,StartType
 }
 }
 'startup' { Get-ScheduledTask | Where-Object {$_.Triggers -and ($_.Triggers | Where-Object {$_.CimClass.CimClassName -match 'Logon|Boot'})} | Select-Object TaskName,TaskPath,State | Out-GridView -Title 'Taches de demarrage'; Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' | Format-List }
 'cleanup' {
 $paths=@($env:TEMP, (Join-Path $env:LOCALAPPDATA 'Temp')) | Select-Object -Unique
 $files=@(foreach($p in $paths){if(Test-Path $p){Get-ChildItem -LiteralPath $p -File -Recurse -Force -ErrorAction SilentlyContinue | Where-Object LastWriteTime -lt (Get-Date).AddDays(-2)}})
 $bytes=($files | Measure-Object Length -Sum).Sum
 Write-Host "Fichiers temporaires anciens : $($files.Count) ; octets : $bytes"
 $ans=Read-Host 'Supprimer ces fichiers temporaires accessibles ? (O/N)'
 if($ans -eq 'O'){
  $removed=0;$failed=0
  foreach($f in $files){try{Remove-Item -LiteralPath $f.FullName -Force -ErrorAction Stop;$removed++}catch{$failed++}}
  Write-Host "Supprimes : $removed ; ignores/verrouilles : $failed"
 }
 $ans=Read-Host 'Vider la corbeille ? (O/N)'
 if($ans -eq 'O'){Clear-RecycleBin -Force -ErrorAction Stop}
 $ans=Read-Host 'Nettoyer le magasin de composants Windows avec DISM ? (O/N)'
 if($ans -eq 'O'){& dism.exe /Online /Cleanup-Image /StartComponentCleanup; Write-Host "Code DISM : $LASTEXITCODE"}
 }
 'keyboard' {
 $reg='HKCU:\Control Panel\Keyboard'
 Get-ItemProperty $reg | Select-Object KeyboardDelay,KeyboardSpeed | Format-List
 $speed=Read-Host 'Vitesse de repetition (0 a 31, vide = conserver)'
 if($speed -match '^(?:[0-9]|[12][0-9]|3[01])$'){Set-ItemProperty $reg -Name KeyboardSpeed -Value $speed}
 $delay=Read-Host 'Delai avant repetition (0 a 3, vide = conserver)'
 if($delay -match '^[0-3]$'){Set-ItemProperty $reg -Name KeyboardDelay -Value $delay}
 Write-Host 'Disposition : FR = AZERTY francais ; US = QWERTY americain ; vide = conserver'
 $layout=Read-Host 'FR / US / vide'
 if($layout -in @('FR','US')){
  $langs=Get-WinUserLanguageList
  $tag=if($layout -eq 'FR'){'fr-FR'}else{'en-US'}
  $tip=if($layout -eq 'FR'){'040C:0000040C'}else{'0409:00000409'}
  $target=$langs | Where-Object LanguageTag -eq $tag | Select-Object -First 1
  if(-not $target){$target=New-WinUserLanguageList $tag | Select-Object -First 1;$langs.Add($target)}
  $target.InputMethodTips.Clear();$target.InputMethodTips.Add($tip)
  $ok=Read-Host "Ajouter/activer la disposition $layout sans retirer les autres langues ? (O/N)"
  if($ok -eq 'O'){Set-WinUserLanguageList $langs -Force;Write-Host 'Disposition enregistree. Une reconnexion peut etre necessaire.'}
 }
 Write-Host 'Reglages de clavier enregistres. Une reconnexion peut etre necessaire.'
 }
 'devices' { Get-CimInstance Win32_PointingDevice | Select-Object Name,DeviceID | Format-Table; Get-CimInstance Win32_Keyboard | Select-Object Name,DeviceID | Format-Table; Write-Host 'Vitesse pointeur Windows: 1 a 20'; $s=Read-Host 'Nouvelle vitesse (vide = conserver)'; if($s -match '^(?:[1-9]|1[0-9]|20)$'){Set-ItemProperty 'HKCU:\Control Panel\Mouse' -Name MouseSensitivity -Value $s; Write-Host 'Applique apres reconnexion.'} }
 }
}catch{Write-Host "Erreur : $_" -ForegroundColor Red}
Read-Host 'Appuyez sur Entree pour fermer'
