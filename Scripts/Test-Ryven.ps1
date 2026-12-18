# Run in a fresh PowerShell 7 process on Windows after a Release build.
param([string]$AssemblyPath = "$PSScriptRoot/../Bloxstrap/bin/Release/net10.0-windows/Ryven.dll")
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$lib=$assembly.GetType('Bloxstrap.Utility.RyvenLibrary',$true)
$opts=$lib.GetNestedType("CursorOptions","NonPublic")
$render=$lib.GetMethod("RenderCursor",[Reflection.BindingFlags]"Static,NonPublic")
$src=[Drawing.Bitmap]::new(4,4)
for ($x=0;$x -lt 4;$x++){for ($y=0;$y -lt 4;$y++){$src.SetPixel($x,$y,[Drawing.Color]::FromArgb(255,50+50*$x,50+50*$y,100))}}
foreach ($type in @("ArrowCursor","ShiftLockCursor")){
 $kind=$lib.GetField($type).GetValue($null)
 foreach ($size in @(4,17,32)){
 foreach ($point in @(0.0,0.5,0.75,1.0)){
 $o=[Activator]::CreateInstance($opts,@($size,$point,$point,$true,$null))
 $im=$render.Invoke($null,@($kind,$src,$o,$false))
 $center=[int]($kind.Size/2)
 $p=$im.GetPixel($center,$center)
 if($im.Width -ne $kind.Size -or $p.A -ne 255){throw "center failed"}
 if($size -eq 4){
 $expected=if($type -eq 'ShiftLockCursor'){150}else{50+50*[Math]::Min([int]($point*4),3)}
 if($p.R -ne $expected){throw "hotspot $p $expected"}
 }
 $count=0
 for ($x=0;$x -lt $im.Width;$x++){for ($y=0;$y -lt $im.Height;$y++){if($im.GetPixel($x,$y).A -gt 0){$count++}}}
 if($count -ne $size*$size){throw "clipping $count for $size"}
 $im.Dispose()
 }}
}
$src.Dispose()
$old=[Bloxstrap.Models.RyvenConfig]::Parse('{"skybox":"test","cursor":"green","shiftLockCursor":"red"}')
if($old.Serialize().Contains('skybox') -or $old.Cursor -ne 'green' -or $old.ShiftLockCursor -ne 'red'){throw 'legacy config'}
$root=(New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("Ryven-test-"+[guid]::NewGuid()))).FullName
$cache=New-Item -ItemType Directory -Path "$root/cache/pack" -Force
$mods=New-Item -ItemType Directory -Path "$root/mods"
'unchanged' | Set-Content "$cache/sky512_bk.tex","$mods/sky512_bk.tex","$cache/sky512_dn.tex"
'my mod' | Set-Content "$mods/sky512_dn.tex","$mods/custom.tex"
$lib.GetMethod("RemoveLegacySky",[Reflection.BindingFlags]"Static,NonPublic").Invoke($null,@("$root/cache","$root/mods"))
if((Test-Path "$mods/sky512_bk.tex") -or !(Test-Path "$mods/sky512_dn.tex") -or !(Test-Path "$mods/custom.tex")){throw "cleanup failed"}
'24 render cases, legacy config and cleanup passed'
$picture=[Drawing.Bitmap]::new(20,20)
$picture.Save("$root/empty.png",[Drawing.Imaging.ImageFormat]::Png)
$failed=$false
try{$lib::LoadCursorImage("$root/empty.png")}catch{$failed=$_.Exception.InnerException -is [IO.InvalidDataException]}
if(!$failed){throw 'blank image accepted'}
for($i=3;$i -lt 13;$i++){for($j=4;$j -lt 9;$j++){$picture.SetPixel($i,$j,[Drawing.Color]::White)}}
$picture.Save("$root/shape.png",[Drawing.Imaging.ImageFormat]::Png)
$trim=$lib::LoadCursorImage("$root/shape.png")
if($trim.Width -ne 10 -or $trim.Height -ne 5){throw 'trim'}
$o=[Activator]::CreateInstance($opts,@(24,0.0,0.0,$false,$null))
$kind=$lib.GetField("ArrowCursor").GetValue($null)
$im=$render.Invoke($null,@($kind,$trim,$o,$true))
if($im.GetPixel(32,32).R -ne 153 -or $im.GetPixel(55,43).A -eq 0 -or $im.GetPixel(56,44).A -ne 0){throw 'dim or dimensions'}
$im.Dispose()
$trim.Dispose()
$picture.Dispose()
'Transparent import rejection, trim, aspect ratio and far cursor passed'
$assembly.GetType("Bloxstrap.Paths").GetMethod("Initialize").Invoke($null,@($root))
$import=$lib.GetMethod('ImportCursor',[Reflection.BindingFlags]'Static,NonPublic')
$trim=$lib::LoadCursorImage("$root/shape.png")
$red=[Activator]::CreateInstance($opts,@(24,0.0,0.0,$false,16711680))
$a=$import.Invoke($null,@($kind,$trim,$red,"Ruby"))
$b=$import.Invoke($null,@($kind,$trim,$o,"Snow"))
$c=$import.Invoke($null,@($kind,$trim,$red,"Duplicate"))
$trim.Dispose()
$preview=[Drawing.Bitmap]::new($a.Preview)
$p=$preview.GetPixel(80,60)
$preview.Dispose()
if($p.R -ne 255 -or $p.G -ne 0 -or $p.B -ne 0 -or $c.Name -ne 'Ruby' -or $a.Id -eq $b.Id){throw "import failed $p $a $b $c"}
'Color, named imports and deduplication passed'
$vm=$assembly.CreateInstance('Bloxstrap.UI.ViewModels.Settings.GraphicsViewModel')
$vm.Profiles[2].ApplyCommand.Execute($null)
$vm.FramerateStep=3
$vm.QualityLevel=12
$vm.PresetName='Test'
$vm.StoreCommand.Execute($null)
$vm.FramerateStep=1
$vm.QualityLevel=4
$vm.RestoreCommand.Execute($null)
if($vm.QualityLevel -ne 12 -or $vm.FramerateStep -ne 3){throw 'restore'}
$vm.UndoCommand.Execute($null)
if($vm.QualityLevel -ne 4 -or $vm.FramerateStep -ne 1){throw 'undo'}
'Preset and undo passed'
$s=[Bloxstrap.App]::Settings
$s.Save()
$vm.FramerateStep=3
$s.Save()
$s.Save()
if(!(Test-Path "$root/Backups/Settings.json")){throw 'backup missing'}
[IO.File]::WriteAllText("$root/Settings.json","{")
if(!$s.Load($false) -or $vm.FramerateStep -ne 1 -or $vm.SavedPresets.Count -ne 1 -or !(Test-Path "$root/Backups/Settings.json.damaged")){throw 'recovery'}
'Settings persistence, backup rotation and recovery passed'
$path="$root/Settings.json"
$before=[IO.File]::ReadAllText($path)
$lock=[IO.File]::Open($path,'Open','ReadWrite','None')
try{if($s.Load($false)){throw 'locked load succeeded'}}finally{$lock.Dispose()}
if($before -ne [IO.File]::ReadAllText($path) -or !$s.Load($false)){throw 'locked file changed'}
$f=[Bloxstrap.App]::FastFlags
foreach($n in @(3,6,8)){
 $vm.QualityLevel=$n
 $f.Save()
 if(!$f.LastSaveSucceeded){throw 'flags write'}
}
[IO.File]::WriteAllText($f.FileLocation,"{")
if(!$f.Load($false) -or $vm.QualityLevel -ne 6){throw 'graphics recovery'}
if(Get-ChildItem $root -Recurse -Filter '*.tmp'){throw "stray file"}
'Locked settings, repeated graphics saves and flag recovery passed'
Write-Output "Isolated test data stored in $root"
$games=[Bloxstrap.GameProfiles]
foreach($url in @('12345','https://www.roblox.com/games/12345/test','roblox://experiences/start?placeId=12345&x=3','roblox-player:1+placelauncherurl:https%3A%2F%2Fexample.com%3Fa%3D0%26placeId%3D12345+foo:1')){
 if($games::ParsePlace($url) -ne 12345){throw "place lookup $url"}
}
foreach($url in @('0','-42','12345abc','?universeId=12345','?placeid=123456789012345678911','?placeId=23abc')){
 if($games::ParsePlace($url) -ne 0){throw "invalid place $url"}
}
$s.Prop.Games.Add([Bloxstrap.GameProfile]::new(12345,"Game","Test"))
$s.Save()
if(!$s.Load($false)){throw 'settings reload'}
$profile=$games::Resolve($s.Prop,'roblox://experiences/start?placeId=12345')
if($profile.Name -ne 'Test' -or $games::Resolve($s.Prop,'6789')){throw "profile resolution"}
$profile.Values['Unrelated']='overwritten'
$flags=$games::Overlay('{"Unrelated":"keep","FFlagDebugGraphicsPreferVulkan":"True"}',$profile) | ConvertFrom-Json
if($flags.Unrelated -ne 'keep' -or $flags.DFIntDebugFRMQualityLevelOverride -ne 12 -or $flags.FFlagDebugGraphicsPreferVulkan -or $vm.QualityLevel -ne 6){throw 'overlay isolation'}
$xml="$root/fps.xml"
$prev="$root/previous.txt"
$apply=[Bloxstrap.Utility.RobloxFramerate].GetMethod('ApplyTo',[Reflection.BindingFlags]'NonPublic,Static')
foreach($value in @('','<int name="FramerateCap">60</int>')){
 $doc='<roblox><Item class="UserGameSettings"><Properties>'+$value+'<int name="Other">7</int></Properties></Item></roblox>'
 [IO.File]::WriteAllText($xml,$doc)
 foreach($rate in @(120,165)){
  $apply.Invoke($null,@($xml,$prev,0,$rate))
  if(![IO.File]::ReadAllText($xml).Contains(">$rate<")){throw "fps $rate"}
 }
 $apply.Invoke($null,@($xml,$prev,0,$null))
 if([IO.File]::ReadAllText($xml) -ne $doc -or (Test-Path $prev)){throw "fps restore"}
}
$launch=[Bloxstrap.LaunchSettings]::new([string[]]@('-player','-force','-nolaunch'))
if(!$launch.ForceFlag.Active -or !$launch.NoLaunchFlag.Active -or $launch.RobloxLaunchMode.ToString() -ne 'Player'){throw 'repair flags'}
'Place links, persisted profiles, isolated graphics, FPS rollback and repair arguments passed'
Add-Type -TypeDefinition @"
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public class ServerDataStub : HttpMessageHandler {
    public string Json;
    public string Query;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) {
        Query = r.RequestUri.Query;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){ Content=new StringContent(Json) });
    }
}
"@
$stub=[ServerDataStub]::new()
$client=[Net.Http.HttpClient]::new($stub)
$dir=[Bloxstrap.Utility.ServerDirectory]::new(456)
$ids=1..6 | ForEach-Object {[guid]::NewGuid().ToString()}
function Read-TestPage($items,$cursor){
 $stub.Json=@{data=$items;nextPageCursor=$cursor}|ConvertTo-Json -Depth 5
 $dir.LoadNextAsync($client,[Threading.CancellationToken]::None).GetAwaiter().GetResult()|Out-Null
}
Read-TestPage @(
 @{id=$ids[0];ping=111;playing=4;maxPlayers=8;fps=57},
 @{id=$ids[1];ping=34;playing=2;maxPlayers=24;fps=60},
 @{id=$ids[2];ping=0;playing=1;maxPlayers=8;fps=$null},
 @{id=$ids[3];ping=11;playing=8;maxPlayers=8},
 @{id='invalid';ping=9;playing=1;maxPlayers=8}
) 'a&b +'
if($dir.Count -ne 3 -or !$dir.HasMore){throw 'invalid/full handling'}
Read-TestPage @(
 @{id=$ids[0];ping=94;playing=6;maxPlayers=8;fps=59},
 @{id=$ids[4];ping=183;playing=11;maxPlayers=12;fps=60},
 @{id=$ids[5];ping=68;playing=20;maxPlayers=24;fps=59}
) 'a&b +'
if($dir.HasMore -or $dir.Count -ne 5 -or !$stub.Query.EndsWith('cursor=a%26b%20%2B')){throw 'duplicate or cursor'}
$ranked=@($dir.Ranked($null,1))
if($ranked[0].Ping -ne 34 -or $ranked[-1].Ping -ne $null -or @($dir.Ranked(100,4)).Count -ne 2){throw 'rank/filter'}
$client.Dispose()
'Server paging, deduplication, ping, missing data, invalid jobs and free slots passed'
$regions=$assembly.GetType('Bloxstrap.Utility.ServerRegions')
$observe=$regions.GetMethod('ObserveAsync',[Reflection.BindingFlags]'NonPublic,Static')
$act=[Bloxstrap.Models.Entities.ActivityData]::new()
$act.JobId=$ids[0]
$act.PlaceId=456
$act.MachineAddress='192.0.2.1'
[Bloxstrap.GlobalCache]::ServerLocation[$act.MachineAddress]='Test City, US'
[Bloxstrap.App]::Settings.Prop.EnableActivityTracking=$true
[Bloxstrap.App]::Settings.Prop.ShowServerDetails=$true
$regionPath=Join-Path $root 'Cache/ServerRegions.json'
$act.ServerType='Reserved'
$observe.Invoke($null,@($act)).GetAwaiter().GetResult()|Out-Null
if(Test-Path $regionPath){throw 'reserved session persisted'}
$act.ServerType='Public'
$observe.Invoke($null,@($act)).GetAwaiter().GetResult()|Out-Null
$raw=[IO.File]::ReadAllText($regionPath)
if($raw.Contains($act.JobId) -or $raw.Contains($act.MachineAddress)){throw 'raw identifiers persisted'}
$readRegions=$regions.GetMethod('Read',[Reflection.BindingFlags]'NonPublic,Static')
if($readRegions.Invoke($null,@()).Count -ne 1){throw 'region cache'}
[Bloxstrap.App]::Settings.Prop.ShowServerDetails=$false
if($readRegions.Invoke($null,@()).Count){throw 'region opt out'}
[Bloxstrap.App]::Settings.Prop.ShowServerDetails=$true
$stale=$raw|ConvertFrom-Json -AsHashtable
$stale[$stale.Keys[0]].Seen=[DateTimeOffset]::UtcNow.AddHours(-7)
[IO.File]::WriteAllText($regionPath,($stale|ConvertTo-Json))
if($readRegions.Invoke($null,@()).Count){throw 'region expiry'}
[IO.File]::WriteAllText($regionPath,$raw)
'Region estimates, opt out, expiry and private session exclusion passed'
Add-Type -AssemblyName PresentationCore
$state=[Bloxstrap.Models.Persistable.DistributionState]::new()
$state.VersionGuid='version-0123456789abcdef'
$state.RecordPlayerChange('version-0123456789abcdee',$false)
$state.VersionGuid='version-0123456789abcdee'
if(!$state.CanRestore('version-0123456789abcdef') -or $state.CanRestore('version-hidden') -or $state.CanRestore('version-0123456789abcdee') -or $state.CanRestore('../invalid')){throw "restore validation"}
$flags=[Bloxstrap.LaunchSettings]::new([string[]]@('-player','-force','-previousplayer',$state.PreviousPlayerVersion))
if($flags.RobloxLaunchMode.ToString() -ne "Player" -or !$flags.ForceFlag.Active -or !$state.CanRestore($flags.PreviousPlayerFlag.Data)){throw "rollback arguments"}
$state.RecordPlayerChange($state.PreviousPlayerVersion,$true)
if(!$state.UsingPreviousPlayer -or $state.CanRestore('version-0123456789abcdef')){throw 'rollback state'}
'Previous Player validation and command parsing passed'
$gif=[Windows.Media.Imaging.GifBitmapEncoder]::new()
foreach($pix in @(255,65280,16711680)){
 $pixels=[int[]]::new(16*16)
 [Array]::Fill[int]($pixels,($pix -bor -16777216))
 $bmp=[Windows.Media.Imaging.BitmapSource]::Create(16,16,96,96,[Windows.Media.PixelFormats]::Bgra32,$null,$pixels,64)
 $gif.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
}
$fs=[IO.File]::Create("$root/test.gif")
$gif.Save($fs)
$fs.Dispose()
$frames=[Activator]::CreateInstance($assembly.GetType('Bloxstrap.Utility.CursorFrames'),@("$root/test.gif"))
$images=$frames.GetType().GetProperty("Images",[Reflection.BindingFlags]"Instance,NonPublic").GetValue($frames)
if($images.Count -ne 3 -or $images[0].GetPixel(1,1).B -lt 200 -or $images[2].GetPixel(1,1).R -lt 200){throw 'frame colors'}
'Three independent GIF frames decoded'
$frames.Dispose()
$feed='<feed xmlns="http://www.w3.org/2005/Atom"><entry><title>Ryven test</title><link href="https://github.com/soax-labs/Ryven/releases/tag/test"/><content type="html">&lt;p&gt;&lt;strong&gt;Faster menus.&lt;/strong&gt; Long text here.&lt;/p&gt;&lt;p&gt;New controls&lt;/p&gt;&lt;h2&gt;Download&lt;/h2&gt;Skip this</content></entry></feed>'
$items=($assembly.GetType("Bloxstrap.Models.NewsItem"))::Parse($feed)
if(!$items[0].Expanded -or $items[0].Highlights -notmatch 'New controls' -or $items[0].Highlights -match 'Skip this|Long text'){throw 'highlights'}
'Release note extraction passed'
