$ErrorActionPreference='Stop'
try {
 $session=New-Object -ComObject Microsoft.Update.Session
 $searcher=$session.CreateUpdateSearcher()
 $result=$searcher.Search("IsInstalled=0 and Type='Driver'")
 $gpu=Get-CimInstance Win32_VideoController | ForEach-Object { $_.Name }
 $candidates=@()
 for($i=0;$i -lt $result.Updates.Count;$i++){
  $u=$result.Updates.Item($i)
  if($u.Title -match 'NVIDIA|AMD|Radeon|Intel.*(Graphics|Display)|Display'){
   $candidates+= $u.Title
  }
 }
 $obj=[ordered]@{ gpu=$gpu; candidates=$candidates; scanned=(Get-Date).ToString('o') }
 $obj | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath "$env:TEMP\FaynnOS_GPU_Update_Check.json" -Encoding UTF8
} catch {
 [ordered]@{error=$_.Exception.Message;scanned=(Get-Date).ToString('o')} | ConvertTo-Json | Set-Content -LiteralPath "$env:TEMP\FaynnOS_GPU_Update_Check.json" -Encoding UTF8
 exit 1
}
