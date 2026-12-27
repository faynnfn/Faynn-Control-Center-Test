# FaynnOS: automatic driver updates offered by Windows Update, including display drivers.
# Does not download arbitrary vendor executables. Runs elevated, logs actions.
$ErrorActionPreference='Stop'
$dir=Join-Path $env:ProgramData 'FaynnOS';New-Item -ItemType Directory -Force -Path $dir|Out-Null
Start-Transcript -Path (Join-Path $dir 'driver-update.log') -Append|Out-Null
try {
 $gpu=Get-CimInstance Win32_VideoController|Select-Object Name,PNPDeviceID,DriverVersion
 $gpu|ConvertTo-Json|Set-Content (Join-Path $dir 'gpu-before.json')
 $session=New-Object -ComObject Microsoft.Update.Session
 $searcher=$session.CreateUpdateSearcher()
 $result=$searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Driver'")
 $selected=New-Object -ComObject Microsoft.Update.UpdateColl
 for($i=0;$i -lt $result.Updates.Count;$i++){
  $update=$result.Updates.Item($i)
  # Windows Update already evaluates applicability against PnP hardware IDs.
  if($update.Title -match 'NVIDIA|AMD|Radeon|Intel|Display|Graphics'){
   if(!$update.EulaAccepted){$update.AcceptEula()}
   [void]$selected.Add($update)
   Write-Output "Driver applicable: $($update.Title)"
  }
 }
 if($selected.Count -eq 0){Write-Output 'No applicable GPU driver updates found';return}
 $downloader=$session.CreateUpdateDownloader();$downloader.Updates=$selected
 $downloadResult=$downloader.Download()
 Write-Output "Download result: $($downloadResult.ResultCode)"
 $installer=$session.CreateUpdateInstaller();$installer.Updates=$selected
 $installResult=$installer.Install()
 Write-Output "Install result: $($installResult.ResultCode); RebootRequired: $($installResult.RebootRequired)"
 $gpu=Get-CimInstance Win32_VideoController|Select-Object Name,PNPDeviceID,DriverVersion
 $gpu|ConvertTo-Json|Set-Content (Join-Path $dir 'gpu-after.json')
}finally{Stop-Transcript|Out-Null}
