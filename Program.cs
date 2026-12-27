using System.Runtime.InteropServices;
using System.Net.Http;using System.Security.Cryptography;using System.IO.Compression;
using System;using System.IO;using System.Linq;using System.Management;using System.Windows.Forms;using System.Diagnostics;using System.Text.Json;using Microsoft.Web.WebView2.WinForms;using Microsoft.Win32;
internal static class Program {[STAThread]static void Main(){ApplicationConfiguration.Initialize();Application.Run(new Center());}}
public sealed class Center:Form{
 const string AppVersion="43.0.0";
 string? updateUrl,updateHash,updateVersion;
 readonly HttpClient updates=new HttpClient();
 readonly WebView2 web=new(){Dock=DockStyle.Fill};
 Process? installing;
 readonly string log=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"FaynnOS","controlcenter.log");
 public Center(){updates.DefaultRequestHeaders.UserAgent.ParseAdd("FaynnControlCenter/43");Text="Faynn Control Center";Width=1200;Height=820;Controls.Add(web);Shown+=async(_,_)=>{try{await web.EnsureCoreWebView2Async();web.CoreWebView2.WebMessageReceived+=Message;DisableGameBar();web.CoreWebView2.Navigate(new Uri(Path.Combine(AppContext.BaseDirectory,"interface.html")).AbsoluteUri);}catch(Exception ex){MessageBox.Show(ex.Message);}};}
 void Send(object x){if(web.CoreWebView2!=null)web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(x));}
 void Record(string s){try{Directory.CreateDirectory(Path.GetDirectoryName(log)!);File.AppendAllText(log,DateTime.Now.ToString("s")+" "+s+Environment.NewLine);}catch{}}
 static void Open(string target){Process.Start(new ProcessStartInfo(target){UseShellExecute=true});}
 static string? Get(JsonElement root,string key){return root.TryGetProperty(key,out var x)?x.ToString():null;}
 void Gpu(string? message=null){using var q=new ManagementObjectSearcher("SELECT Name,PNPDeviceID,DriverVersion,Status FROM Win32_VideoController");var g=q.Get().Cast<ManagementObject>().FirstOrDefault();var last=@"C:\ProgramData\FaynnOS\driver-update.log";var update=File.Exists(last)?File.ReadLines(last).TakeLast(1).FirstOrDefault():"Aucune recherche enregistrée";Send(new{type="gpuStatus",name=g?["Name"]?.ToString()??"GPU inconnu",driverVersion=g?["DriverVersion"]?.ToString()??"Non disponible",status=g?["Status"]?.ToString()??"Inconnu",updateStatus=message??update});}
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll", SetLastError=true)] static extern bool SystemParametersInfo(uint action,uint param,ref int value,uint flags);
 static string Wmi(string cls,string field){try{using var q=new ManagementObjectSearcher("SELECT "+field+" FROM "+cls);return string.Join(" | ",q.Get().Cast<ManagementObject>().Select(x=>x[field]?.ToString()).Where(x=>!string.IsNullOrWhiteSpace(x)).Take(4));}catch{return "Non disponible";}}
 void AnalyzePc(){
  string cpu=Wmi("Win32_Processor","Name"),gpu=Wmi("Win32_VideoController","Name"),driver=Wmi("Win32_VideoController","DriverVersion"),board=Wmi("Win32_BaseBoard","Product"),maker=Wmi("Win32_BaseBoard","Manufacturer"),ram=Wmi("Win32_ComputerSystem","TotalPhysicalMemory"),os=Wmi("Win32_OperatingSystem","Caption"),storage="Non disponible";
  try{storage=string.Join(" | ",DriveInfo.GetDrives().Where(d=>d.IsReady && d.DriveType==DriveType.Fixed).Select(d=>d.Name+" "+Math.Round(d.TotalSize/1073741824.0,1)+" Go (libre "+Math.Round(d.AvailableFreeSpace/1073741824.0,1)+" Go)"));}catch{}
  try{ram=(Math.Round(double.Parse(ram,System.Globalization.CultureInfo.InvariantCulture)/1073741824.0,1)).ToString()+" Go";}catch{}
  string tpm="Non disponible";try{using var q=new ManagementObjectSearcher(@"root\CIMV2\Security\MicrosoftTpm","SELECT IsEnabled_InitialValue,SpecVersion FROM Win32_Tpm");var x=q.Get().Cast<ManagementObject>().FirstOrDefault();if(x!=null)tpm=(x["IsEnabled_InitialValue"]?.ToString()=="True"?"Activé":"Désactivé")+" | "+x["SpecVersion"];}catch{}
  string secure="Non disponible";try{using var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State");secure=(k?.GetValue("UEFISecureBootEnabled")?.ToString()=="1")?"Activé":"Désactivé ou indisponible";}catch{}
  Send(new{type="pcAnalysis",cpu,gpu,driver,board=maker+" "+board,ram,os,storage,tpm,secure,virtualization=Wmi("Win32_Processor","VirtualizationFirmwareEnabled"),vbs="Non vérifié",iommu="Non vérifié",isolation="Non vérifié"});
 }

 static void DisableGameBar(){
  try{
   using var game=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
   game.SetValue("UseNexusForGameBarEnabled",0,RegistryValueKind.DWord);
   using var dvr=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\GameDVR");
   dvr.SetValue("AppCaptureEnabled",0,RegistryValueKind.DWord);
   using var cfg=Registry.CurrentUser.CreateSubKey(@"System\GameConfigStore");
   cfg.SetValue("GameDVR_Enabled",0,RegistryValueKind.DWord);
  }catch(Exception ex){System.Diagnostics.Debug.WriteLine("Game Bar: "+ex.Message);}
 }
 async void Message(object? sender,Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e){try{using var doc=JsonDocument.Parse(e.WebMessageAsJson);var r=doc.RootElement;var type=Get(r,"type");var page=Get(r,"page")??"";
 if(type=="checkUpdates"){
  try{
   using var response=await updates.GetAsync("https://api.github.com/repos/faynnfn/Faynn-Control-Center/releases/latest");
   if(!response.IsSuccessStatusCode)throw new Exception("Aucune Release publiée ou GitHub indisponible (HTTP "+(int)response.StatusCode+").");
   using var release=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
   var tag=release.RootElement.GetProperty("tag_name").GetString()??"";
   if(!Version.TryParse(tag.TrimStart('v','V'),out var remote))throw new Exception("Version GitHub non reconnue : "+tag);
   if(remote<=Version.Parse(AppVersion)){Send(new{type="updateStatus",message="Faynn Control Center est à jour (v"+AppVersion+").",available=false});return;}
   string? url=null,sha=null;
   foreach(var asset in release.RootElement.GetProperty("assets").EnumerateArray()){
    if(asset.GetProperty("name").GetString()=="FaynnControlCenter-win-x64.zip")url=asset.GetProperty("browser_download_url").GetString();
    if(asset.GetProperty("name").GetString()=="FaynnControlCenter-win-x64.zip.sha256")sha=asset.GetProperty("browser_download_url").GetString();
   }
   if(url==null||sha==null)throw new Exception("La Release doit contenir FaynnControlCenter-win-x64.zip et son fichier .sha256.");
   updateUrl=url;updateHash=sha;updateVersion=remote.ToString();
   Send(new{type="updateStatus",message="Version "+tag+" disponible.",available=true,version=tag});
  }catch(Exception ex){Send(new{type="updateStatus",message="Vérification impossible : "+ex.Message,available=false});}
  return;
 }
 if(type=="installUpdate"){
  if(updateUrl==null||updateHash==null||updateVersion==null){Send(new{type="updateStatus",message="Vérifiez d'abord les mises à jour.",available=false});return;}
  try{
   var temp=Path.Combine(Path.GetTempPath(),"FaynnUpdate-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
   var archive=Path.Combine(temp,"package.zip");
   using(var response=await updates.GetAsync(updateUrl,HttpCompletionOption.ResponseHeadersRead)){
    response.EnsureSuccessStatusCode();var total=response.Content.Headers.ContentLength;await using var input=await response.Content.ReadAsStreamAsync();await using var output=File.Create(archive);
    var buffer=new byte[65536];long done=0;int n;while((n=await input.ReadAsync(buffer))>0){await output.WriteAsync(buffer.AsMemory(0,n));done+=n;if(total>0)Send(new{type="updateProgress",percent=(int)Math.Min(100,done*100/total.Value)});}
   }
   var expected=(await updates.GetStringAsync(updateHash)).Split(new[]{' ','\r','\n','\t'},StringSplitOptions.RemoveEmptyEntries)[0].Trim().ToLowerInvariant();
   var actual=Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(archive))).ToLowerInvariant();
   if(expected.Length!=64||expected!=actual)throw new Exception("SHA-256 incorrect : téléchargement rejeté.");
   using(var zip=ZipFile.OpenRead(archive))foreach(var entry in zip.Entries){var relative=entry.FullName.Replace('\\','/');if(relative.StartsWith('/')||relative.Split('/').Contains(".."))throw new Exception("Archive non sûre.");}
   var script=Path.Combine(AppContext.BaseDirectory,"FaynnUpdater.ps1");if(!File.Exists(script))throw new FileNotFoundException("FaynnUpdater.ps1 introuvable");
   var args="-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -Archive \""+archive+"\" -Target \""+AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)+"\" -ProcessId "+Environment.ProcessId;
   Process.Start(new ProcessStartInfo("powershell.exe",args){UseShellExecute=false,CreateNoWindow=true});
   Send(new{type="updateStatus",message="Archive vérifiée. Installation au redémarrage...",available=false});
   BeginInvoke(new Action(Close));
  }catch(Exception ex){Send(new{type="updateStatus",message="Installation interrompue : "+ex.Message,available=true});}
  return;
 }
 if(type=="installedApps"){
  var names=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var root in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var path in new[]{@"Software\Microsoft\Windows\CurrentVersion\Uninstall",@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}){
   using var key=root.OpenSubKey(path);if(key==null)continue;
   foreach(var sub in key.GetSubKeyNames()){using var item=key.OpenSubKey(sub);var name=item?.GetValue("DisplayName") as string;if(!string.IsNullOrWhiteSpace(name))names.Add(name.Trim());}
  }
  Send(new{type="installedApps",names=names.OrderBy(x=>x).ToArray()});return;
 }
 if(type=="openApp" || type=="uninstallApp"){
  var name=Get(r,"name")??"";
  if(string.IsNullOrWhiteSpace(name)){Send(new{type="nativeResult",title="Application non sélectionnée",success=false});return;}
  string? command=null;string? location=null;
  foreach(var root in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var path in new[]{@"Software\Microsoft\Windows\CurrentVersion\Uninstall",@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}){
   using var key=root.OpenSubKey(path);if(key==null)continue;
   foreach(var sub in key.GetSubKeyNames()){using var item=key.OpenSubKey(sub);if(!string.Equals(item?.GetValue("DisplayName") as string,name,StringComparison.OrdinalIgnoreCase))continue;
    command=item?.GetValue("UninstallString") as string;location=item?.GetValue("InstallLocation") as string;break;
   }
  }
  if(type=="uninstallApp"){
   if(string.IsNullOrWhiteSpace(command)){Send(new{type="nativeResult",title="Désinstallation indisponible",success=false,text="Aucune commande de désinstallation enregistrée pour "+name});return;}
   if(MessageBox.Show("Désinstaller "+name+" ?","Faynn Control Center",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   var psi=new ProcessStartInfo("cmd.exe","/d /s /c "+"\""+command+"\""){UseShellExecute=true,Verb="runas"};
   Process.Start(psi);Send(new{type="nativeResult",title="Désinstallateur lancé",success=false,text="Suivez l'assistant de "+name+". La suppression n'est pas encore vérifiée."});return;
  }
  if(!string.IsNullOrWhiteSpace(location) && Directory.Exists(location)){
   var exe=Directory.GetFiles(location,"*.exe",SearchOption.TopDirectoryOnly).FirstOrDefault(x=>Path.GetFileNameWithoutExtension(x).Contains(name.Replace(" ",""),StringComparison.OrdinalIgnoreCase)) ?? Directory.GetFiles(location,"*.exe",SearchOption.TopDirectoryOnly).FirstOrDefault();
   if(exe!=null){Process.Start(new ProcessStartInfo(exe){UseShellExecute=true});Send(new{type="nativeResult",title="Ouverture demandée",text=name});return;}
  }
  Send(new{type="nativeResult",title="Exécutable introuvable",success=false,text="Impossible de localiser le lancement de "+name});return;
 }
 if(type=="settingsState"){
  foreach(var entry in new[]{("Mode Jeu",@"Software\Microsoft\GameBar","AutoGameModeEnabled"),("Icônes centrées",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarAl"),("Widgets",@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","TaskbarDa"),("Transparence",@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency")}){using var key=Registry.CurrentUser.OpenSubKey(entry.Item2);var val=key?.GetValue(entry.Item3);if(val!=null)Send(new{type="settingState",name=entry.Item1,enabled=Convert.ToInt32(val)==1});}return;
 }
 if(type=="deviceDetect"){
  var dev=Get(r,"device")??"";var cls=dev=="mouse"?"Win32_PointingDevice":dev=="keyboard"?"Win32_Keyboard":"Win32_PnPEntity";
  var names=Wmi(cls,"Name");Send(new{type="deviceInfo",device=dev,name=names});return;
 }
 if(type=="pcAnalyze"){AnalyzePc();return;}
 if(type=="v35"){
 var action=Get(r,"action")??"";
 if(action=="keyboard" || action=="mouse"){
  var speed=Get(r,"speed")??"";var delay=Get(r,"delay")??"";
  if(!int.TryParse(speed,out int n) || n<0 || n>(action=="mouse"?20:31))return;
  if(action=="keyboard"){
   if(!int.TryParse(delay,out int t)||t<0||t>3)return;
   using var k=Registry.CurrentUser.CreateSubKey(@"Control Panel\Keyboard");
   k.SetValue("KeyboardSpeed",n.ToString());k.SetValue("KeyboardDelay",t.ToString());
  }else{using var k=Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse");k.SetValue("MouseSensitivity",n.ToString());}
  int value=n;bool applied;
  if(action=="mouse") applied=SystemParametersInfo(0x0071u,0,ref value,3);
  else {applied=SystemParametersInfo(0x000Bu,(uint)n,ref value,3);value=int.Parse(delay);applied=SystemParametersInfo(0x0017u,(uint)value,ref value,3)&&applied;}
  int current=0;bool read=SystemParametersInfo(action=="mouse"?0x0070u:0x000Au,0,ref current,0);
  bool verified=applied&&read&&current==n;
  if(verified&&action=="keyboard"){int currentDelay=0;verified=SystemParametersInfo(0x0016u,0,ref currentDelay,0)&&currentDelay==int.Parse(delay);}
  Send(new{type="nativeResult",title="Périphériques",success=verified,text=verified?"Appliqué et vérifié dans Windows.":"Non vérifié : Windows ne retourne pas la valeur demandée (ou l'API a échoué)."});return;
 }
 if(action=="layout"){
  var layout=Get(r,"layout")??"";
  if(layout!="FR"&&layout!="US")return;
  var tag=layout=="FR"?"fr-FR":"en-US";
  var tip=layout=="FR"?"040C:0000040C":"0409:00000409";
  var cmd="$l=Get-WinUserLanguageList;$t=$l|Where-Object LanguageTag -eq '"+tag+"'|Select-Object -First 1;if(-not $t){$t=(New-WinUserLanguageList '"+tag+"')[0];$l.Add($t)};$t.InputMethodTips.Clear();$t.InputMethodTips.Add('"+tip+"');Set-WinUserLanguageList $l -Force";
  var encoded=Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(cmd));
  using var p=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -NonInteractive -EncodedCommand "+encoded){UseShellExecute=false,CreateNoWindow=true});
  p?.WaitForExit();Send(new{type="nativeResult",title="Clavier",text=p?.ExitCode==0?"Disposition ajoutée. Reconnexion parfois nécessaire.":"Échec de la configuration de la disposition."});return;
 }
 if(action=="cleanup"){
  if(MessageBox.Show("Supprimer les fichiers temporaires utilisateur de plus de 48 heures ?","FaynnOS",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  var dir=Path.GetTempPath();int removed=0,failed=0;
  foreach(var file in Directory.EnumerateFiles(dir,"*",SearchOption.AllDirectories)){
   try{var info=new FileInfo(file);if(info.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-2)){info.Delete();removed++;}}catch{failed++;}
  }
  Send(new{type="nativeResult",title="Nettoyage",text=$"Supprimés : {removed} | Ignorés : {failed}"});return;
 }
 }
 if(type=="v32"){
 var action=Get(r,"action")??"";
 if(!new[]{"network","rss","power","services","startup","devices","tcp","restore","cleanup","keyboard"}.Contains(action))return;
 var script=Path.Combine(AppContext.BaseDirectory,"Native-v32.ps1");
 if(!File.Exists(script)){Send(new{type="nativeResult",title="v32",text="Module absent"});return;}
 var psi=new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+script+"\" -Action "+action){UseShellExecute=true,Verb="runas"};
 try {Process.Start(psi);Send(new{type="nativeResult",title="v32",success=false,text="Outil lancé, modification non encore vérifiée : "+action});}catch(Exception ex){Send(new{type="nativeResult",title="v32",text=ex.Message});}return;
 }
 if(type=="gpuRefresh"||type=="pageInfo"&&page=="Graphisme"){Gpu();return;}
 if(type=="gpuCheck"){Gpu("Recherche Windows Update en cours...");var script=Path.Combine(AppContext.BaseDirectory,"Check-GPU-Drivers.ps1");if(!File.Exists(script))throw new FileNotFoundException("Module de recherche absent",script);var resultPath=Path.Combine(Path.GetTempPath(),"FaynnOS_GPU_Update_Check.json");if(File.Exists(resultPath))File.Delete(resultPath);await System.Threading.Tasks.Task.Run(()=>{using var proc=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+script+"\""){UseShellExecute=false,CreateNoWindow=true});proc?.WaitForExit();});if(File.Exists(resultPath)){using var result=JsonDocument.Parse(File.ReadAllText(resultPath));var root=result.RootElement;var err=Get(root,"error");if(!string.IsNullOrEmpty(err)){Gpu("Recherche impossible : "+err);}else{var updates=root.GetProperty("candidates");var count=updates.ValueKind==JsonValueKind.Array?updates.GetArrayLength():updates.ValueKind==JsonValueKind.String?1:0;Gpu(count==0?"Aucun pilote graphique proposé par Windows Update":count+" pilote(s) graphique(s) proposé(s)");Send(new{type="nativeResult",title="Pilotes proposés par Windows Update",text=count==0?"Aucun pilote graphique applicable trouvé.":updates.ToString()});}}else Gpu("Aucun résultat de recherche");return;}
 if(type=="installApp"||type=="uninstallApp"){var name=Get(r,"name")??"";var ids=new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"Google Chrome","Google.Chrome"},{"Firefox","Mozilla.Firefox"},{"Steam","Valve.Steam"},{"Discord","Discord.Discord"},{"Spotify","Spotify.Spotify"},{"7-Zip","7zip.7zip"},{"OBS Studio","OBSProject.OBSStudio"},{"VLC","VideoLAN.VLC"},{"Notepad++","Notepad++.Notepad++"},{"Visual Studio Code","Microsoft.VisualStudioCode"},{"Brave","Brave.Brave"},{"Opera","Opera.Opera"},{"Telegram","Telegram.TelegramDesktop"},{"Bitwarden","Bitwarden.Bitwarden"},{"Everything","voidtools.Everything"}};
 if(!ids.TryGetValue(name,out var id)){MessageBox.Show("Cette application n'a pas encore d'identifiant WinGet validé : "+name);return;}
 if(type=="installApp"){
  if(installing!=null&&!installing.HasExited){Send(new{type="installProgress",status="Une installation est déjà en cours.",percent=0});return;}
  var psi=new ProcessStartInfo("winget.exe","install --id "+id+" --exact --source winget --accept-package-agreements --accept-source-agreements --disable-interactivity") {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  var proc=new Process{StartInfo=psi,EnableRaisingEvents=true};installing=proc;
  proc.Start();Send(new{type="installProgress",status="Installation de "+name+" en cours",percent=5});
  _=System.Threading.Tasks.Task.Run(async()=>{
    try{int pct=5;while(!proc.HasExited){await System.Threading.Tasks.Task.Delay(800);pct=Math.Min(90,pct+1);BeginInvoke(new Action(()=>Send(new{type="installProgress",status="Installation en cours (progression estimée)",percent=pct})));}
    var code=proc.ExitCode;BeginInvoke(new Action(()=>Send(new{type="installProgress",status=code==0?"Installation terminée":"Échec WinGet : code "+code,percent=code==0?100:0,finished=true})));
    }catch(Exception ex){BeginInvoke(new Action(()=>Send(new{type="installProgress",status=ex.Message,percent=0,finished=true})));}
    finally{proc.Dispose();if(installing==proc)installing=null;}
  });return;
 }
 var command="uninstall";Process.Start(new ProcessStartInfo("winget.exe",command+" --id "+id+" --exact --source winget"){UseShellExecute=true});return;}
 if(type=="startupList"){using var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");using var disabled=Registry.CurrentUser.OpenSubKey(@"Software\FaynnOS\DisabledStartup");var names=run?.GetValueNames()??Array.Empty<string>();var lines=names.Select(n=>"ACTIF | "+n+" | "+run?.GetValue(n)).Concat((disabled?.GetValueNames()??Array.Empty<string>()).Select(n=>"DÉSACTIVÉ | "+n));Send(new{type="nativeResult",title="Démarrage utilisateur (HKCU Run)",text=string.Join("\n",lines)});return;}
 if(type=="startupToggle"){var name=Get(r,"name")??"";if(name.Length==0)return;using var run=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");using var disabled=Registry.CurrentUser.CreateSubKey(@"Software\FaynnOS\DisabledStartup");if(run.GetValue(name) is string cmd){if(MessageBox.Show("Désactiver au démarrage : "+name+" ?","FaynnOS",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;disabled.SetValue(name,cmd);run.DeleteValue(name,false);}else if(disabled.GetValue(name) is string saved){run.SetValue(name,saved);disabled.DeleteValue(name,false);}else{MessageBox.Show("Entrée introuvable dans HKCU Run : "+name);return;}Record("startupToggle "+name);Send(new{type="nativeResult",title="Démarrage",text="État modifié pour "+name});return;}
 if(type=="gameProfile"){using var dlg=new OpenFileDialog{Title="Sélectionner l'exécutable du jeu",Filter="Exécutables (*.exe)|*.exe",CheckFileExists=true};if(dlg.ShowDialog()!=DialogResult.OK)return;var mode=Get(r,"mode")??"performance";var value=mode=="economy"?"GpuPreference=1;":mode=="system"?"GpuPreference=0;":"GpuPreference=2;";using var reg=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");reg.SetValue(dlg.FileName,value,RegistryValueKind.String);Record("gameProfile "+dlg.FileName+" "+mode);Send(new{type="nativeResult",title="Profil graphique du jeu",text=dlg.FileName+"\nPréférence GPU : "+mode+"\nWindows peut nécessiter un redémarrage du jeu."});return;}
 if(type=="diagnostic"){var key=Get(r,"name")??"";if(key=="system"){var disk=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);using var q=new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");var ram=q.Get().Cast<ManagementObject>().FirstOrDefault()?["TotalPhysicalMemory"]?.ToString()??"0";var gb=long.TryParse(ram,out var n)?(n/1073741824.0).ToString("F1"):"?";Send(new{type="nativeResult",title="Informations système",text=$"Windows : {Environment.OSVersion} | CPU logiques : {Environment.ProcessorCount} | RAM : {gb} Go | Disque libre : {disk.AvailableFreeSpace/1073741824.0:F1} Go"});return;}
 if(key=="network"){var lines=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).Select(x=>x.Name+" | "+x.NetworkInterfaceType+" | "+(x.Speed/1000000)+" Mbit/s (lien)");Send(new{type="nativeResult",title="Cartes réseau actives",text=string.Join("\n",lines)});return;}
 if(key=="ping"){using var ping=new System.Net.NetworkInformation.Ping();var reply=await ping.SendPingAsync("1.1.1.1",3000);Send(new{type="nativeResult",title="Latence vers 1.1.1.1",text=reply.Status==System.Net.NetworkInformation.IPStatus.Success?reply.RoundtripTime+" ms":"Échec : "+reply.Status});return;}
 if(key=="cleanup"){var path=Path.GetTempPath();long total=0;int count=0;foreach(var file in Directory.EnumerateFiles(path)){try{total+=new FileInfo(file).Length;count++;}catch{}}if(MessageBox.Show($"Supprimer {count} fichiers temporaires accessibles ({total/1048576.0:F1} Mo) ?","FaynnOS",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;int deleted=0;foreach(var file in Directory.EnumerateFiles(path)){try{File.Delete(file);deleted++;}catch{}}Send(new{type="nativeResult",title="Nettoyage terminé",text=deleted+" fichiers supprimés; fichiers verrouillés conservés."});Record("cleanup "+deleted);return;}}
 if(type=="nativeAction"){
 if(page=="BIOS"||page=="Infos"){
 using var board=new ManagementObjectSearcher("SELECT Manufacturer,Product FROM Win32_BaseBoard");using var bios=new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");var b=board.Get().Cast<ManagementObject>().FirstOrDefault();var v=bios.Get().Cast<ManagementObject>().FirstOrDefault();Send(new{type="nativeResult",title="Carte mère et BIOS",text=(b?["Manufacturer"]?.ToString()??"Inconnu")+" "+(b?["Product"]?.ToString()??"")+"\nBIOS : "+(v?["SMBIOSBIOSVersion"]?.ToString()??"Inconnu")});return;}
 if(page=="Graphisme"){Gpu();return;}
 if(page=="Réseau"){var adapters=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up).Select(x=>x.Name+" : "+(x.Speed/1000000)+" Mbit/s");Send(new{type="nativeResult",title="Réseau",text=string.Join("\n",adapters)});return;}
 if(page=="Nettoyage"){Send(new{type="nativeResult",title="Nettoyage",text="Utilise le bouton Analyser et nettoyer pour supprimer les fichiers temporaires utilisateur avec confirmation."});return;}
 if(page=="Démarrage"){Send(new{type="nativeResult",title="Démarrage",text="Utilise Afficher puis Basculer pour gérer les entrées HKCU Run."});return;}
 if(page=="Système"){
 var path=Path.Combine(AppContext.BaseDirectory,"FaynnOS-Gaming.ps1");if(!File.Exists(path)){Send(new{type="nativeResult",title="Alimentation",text="Module FaynnOS-Gaming.ps1 absent."});return;}
 if(MessageBox.Show("Appliquer le profil d'alimentation FaynnOS Gaming ?","FaynnOS",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
 using var proc=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+path+"\""){UseShellExecute=true,Verb="runas"});Send(new{type="nativeResult",title="Alimentation",text="Module FaynnOS Gaming lancé. Vérifie son résultat dans Windows."});return;}
 if(page=="Mise à jour"){using var q=new ManagementObjectSearcher("SELECT Caption,Version,BuildNumber FROM Win32_OperatingSystem");var w=q.Get().Cast<ManagementObject>().FirstOrDefault();Send(new{type="nativeResult",title="Version de Windows",text=(w?["Caption"]?.ToString()??"Windows")+" | "+(w?["Version"]?.ToString()??"?")+" | build "+(w?["BuildNumber"]?.ToString()??"?")});return;}
 if(page=="Périphériques"){using var q=new ManagementObjectSearcher("SELECT Name FROM Win32_PointingDevice");Send(new{type="nativeResult",title="Souris détectées",text=string.Join("\n",q.Get().Cast<ManagementObject>().Select(x=>x["Name"]?.ToString()))});return;}
 Send(new{type="nativeResult",title="Action indisponible",text="Ce bouton n'a pas d'équivalent Windows universel : "+page});return;}
 if(type=="cancelInstall"){if(installing!=null&&!installing.HasExited){installing.Kill(true);Send(new{type="installProgress",status="Annulation demandée",percent=0,finished=true});}return;}
 if(type=="setting"){var key=Get(r,"name")??"";var value=Get(r,"value")??"";
 using var personal=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
 if(key=="theme"){var dark=value!="Clair";personal.SetValue("AppsUseLightTheme",dark?0:1,RegistryValueKind.DWord);personal.SetValue("SystemUsesLightTheme",dark?0:1,RegistryValueKind.DWord);}
 else if(key=="Transparence")personal.SetValue("EnableTransparency",value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:0,RegistryValueKind.DWord);
 else if(key=="Mode Jeu"){
  using var game=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\GameBar");
  game.SetValue("AutoGameModeEnabled",value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:0,RegistryValueKind.DWord);
  var actual=Convert.ToInt32(game.GetValue("AutoGameModeEnabled",-1));
  bool ok=actual==(value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:0);
  Send(new{type="nativeResult",title=ok?"Mode Jeu enregistré":"Mode Jeu non vérifié",success=ok,text=ok?"Préférence Mode Jeu enregistrée et relue dans Windows.":"La valeur demandée n'a pas été retrouvée."});return;
 }
 else if(key=="Icônes centrées"){using var adv=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");adv.SetValue("TaskbarAl",value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:0,RegistryValueKind.DWord);}
 else if(key=="Widgets"){using var adv=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");adv.SetValue("TaskbarDa",value.Equals("true",StringComparison.OrdinalIgnoreCase)?1:0,RegistryValueKind.DWord);}
 else {Send(new{type="nativeResult",title="Réglage non appliqué",text="Ce paramètre nécessite une méthode native spécifique : "+key});return;}
 SendMessageTimeout(new IntPtr(0xffff),0x001A,IntPtr.Zero,IntPtr.Zero,2,1500,out _);Record("Written "+key+"="+value);Send(new{type="nativeResult",title="Paramètre écrit",success=false,text=key+" : valeur enregistrée dans le registre, mais effet Windows non vérifié."});return;}
 }
 catch(Exception ex){Record("ERROR "+ex);MessageBox.Show(ex.Message,"Faynn Control Center");}}
 void RunScript(){var script=Path.Combine(AppContext.BaseDirectory,"Auto-GPU-Drivers.ps1");if(!File.Exists(script))throw new FileNotFoundException("Module GPU introuvable",script);using var p=Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+script+"\""){UseShellExecute=true,Verb="runas"});p?.WaitForExit();}
}
