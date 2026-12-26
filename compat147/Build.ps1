param([Parameter(Mandatory)][string]$GameDir,[Parameter(Mandatory)][string]$TestDir,[Parameter(Mandatory)][string]$LegacyProtobuf,[string[]]$names,[switch]$prep)
$ErrorActionPreference='Stop'
$g=(Resolve-Path $GameDir).Path
$test=(Resolve-Path $TestDir).Path
$LegacyProtobuf=(Resolve-Path $LegacyProtobuf).Path
Set-Location $PSScriptRoot
$managed="$g\Beat Saber_Data\Managed"
Add-Type -Path "$test\Libs\Mono.Cecil.dll"
$refs=@{}
foreach($d in @("$test\Unmodified","$pwd\xr\Libs","$pwd\xr\Plugins","$g\Plugins","$g\Libs",$managed)){foreach($f in Get-ChildItem $d -File -Filter *.dll){try{$an=[Reflection.AssemblyName]::GetAssemblyName($f.FullName);$refs[$an.Name]=$f.FullName}catch{}}}
foreach($d in 'refs','bin','res'){New-Item $d -Type Directory -Force|Out-Null}
if($prep){
$res=[Mono.Cecil.DefaultAssemblyResolver]::new()
foreach($d in @($managed,"$g\Libs","$g\Plugins","$test\Unmodified")){$res.AddSearchDirectory($d)}
$rp=[Mono.Cecil.ReaderParameters]::new()
$rp.AssemblyResolver=$res
foreach($k in $refs.Keys){
if($k -notin "UnityEngine.CoreModule","UnityEngine.SpatialTracking","FinalIK","DynamicBone","BSML","BeatSaberMarkupLanguage" -and ($k -match '^(System|Microsoft|Unity|mscorlib|netstandard|Mono|Newtonsoft|IPA|0Harmony|SiraUtil|BSML|BeatSaberMarkupLanguage|Steamworks|Oculus|Bouncy|protobuf)' -or $refs[$k] -notlike "$managed\*")){continue}
$m=[Mono.Cecil.ModuleDefinition]::ReadModule($refs[$k],$rp)
foreach($t in $m.GetTypes()){
if($t.Name -eq '<Module>'){continue}
if($k -like "UnityEngine.*" -and $t.Name -notin "Renderer","Object","TrackedPoseDriver"){continue}; if($t.IsNested){$t.IsNestedPublic=$true}else{$t.IsPublic=$true}
foreach($a in $t.Methods){if($a.Name -eq "PerformUpdate"){$a.IsPublic=$true}; if(!(($t.Name -eq "SelectableCell" -and $a.Name -eq "Start") -or ($k -in "BSML","BeatSaberMarkupLanguage" -and $a.Name -eq "OnDestroy")) -and !$a.IsRuntimeSpecialName -and ($a.Name -notin "DidActivate","DidDeactivate","BackButtonWasPressed","Reinitialize","SelectionDidChange","HighlightDidChange","WasPreparedForReuse","LoadResourcesBeforeInstallAsync","InitiateSolver" -or (!$a.IsFamily -and !$a.IsFamilyOrAssembly) -or $t.Name -eq "NoteCutSoundEffectManager")){$a.IsPublic=$true}}
foreach($a in $t.Fields){if($a.Name -notin $t.Events.Name){$a.IsPublic=$true;$a.IsInitOnly=$false}}
}
try{$m.Write("$pwd\refs\$k.dll")}catch{Write-Output "$k $_"}
$m.Dispose()
}
}
foreach($d in 'refs','bin'){foreach($f in Get-ChildItem $d -Filter *.dll){if($f.Length -and $f.BaseName -ne "Zenject-usage"){$refs[$f.BaseName]=$f.FullName}}}
foreach($n in $names){
$proj=Get-ChildItem src -Recurse -Filter "$n.csproj"|Where-Object FullName -notmatch '\\Unity\\'|Select-Object -First 1
if(!$proj){throw "missing $n"}
$dir=$proj.Directory.FullName
$orig=[Mono.Cecil.ModuleDefinition]::ReadModule("$test\Unmodified\$n.dll")
$refs["protobuf-net"]=if($n -eq "BetterSongSearch"){$LegacyProtobuf}else{"$g\Libs\protobuf-net.dll"}
$opts=@('/nostdlib+','/target:library','/optimize+','/unsafe+','/langversion:preview','/define:RELEASE,LATEST,V1_47_0','/warn:0',"/out:bin\$n.dll")
foreach($k in $refs.Keys){if($k -ne $orig.Assembly.Name.Name -and $k -ne $n -and $k -notin 'CustomPlatforms','CustomFloorPlugin' -and $refs[$k] -notlike '*\Unmodified\*' -or ($k -in 'Heck','Chroma','MultiplayerCore' -and $k -ne $n)){$opts+='/reference:"'+$refs[$k]+'"'}}
foreach($r in $orig.Resources){if($r -is [Mono.Cecil.EmbeddedResource]){$file="res\$n.$($r.Name)";[IO.File]::WriteAllBytes("$pwd\$file",$r.GetResourceData());if($n -eq "CustomAvatar" -and $r.Name -eq "CustomAvatar.Resources.Assets"){Copy-Item "$dir\Resources\Assets" $file -Force};$opts+='/resource:"'+$file+'",'+$r.Name}}
if($n -eq 'CustomAvatar'){foreach($alias in 'FinalIK','DynamicBone'){$opts+='/reference:BeatSaber'+$alias+'="'+$pwd+'\refs\'+$alias+'.dll"'}}
$assemblyVersion = $orig.Assembly.Name.Version
if ($n -eq 'ImageFactory') {
    $manifest = Get-Content -Raw -LiteralPath "$dir\manifest.json" | ConvertFrom-Json
    if ($manifest.id -ne $n -or $manifest.gameVersion -ne '1.47.0') { throw 'Unexpected ImageFactory manifest' }
    $assemblyVersion = [version]($manifest.version.Split('+')[0] + '.0')
    Copy-Item -LiteralPath "$dir\manifest.json" -Destination "res\ImageFactory.ImageFactory.manifest.json" -Force
}
if (!(Get-ChildItem $dir -Filter AssemblyInfo.cs -Recurse | Select-String 'assembly: AssemblyVersion')) {
    ('[assembly:System.Reflection.AssemblyVersion("' + $assemblyVersion + '")]') | Set-Content "res\$n.version.cs"
    $opts += "res\$n.version.cs"
}
$opts+=Get-ChildItem $dir -Recurse -Filter *.cs | Where-Object FullName -notmatch '\\(obj|bin|UnityProject)\\' | Where-Object Name -notin "PlatformAuthenticationTokenProviderPatch.cs","GraphAPIClientPatch.cs","LoggingPatch.cs" | ForEach-Object {'"'+$_.FullName+'"'}
$opts|Set-Content "$n.rsp"
& .\roslyn\tasks\net472\csc.exe /noconfig /nologo ("@"+$n+".rsp") > "$n.log"
if($LASTEXITCODE){throw "Build failed. See $n.log"}
$refs[$orig.Assembly.Name.Name]="$pwd\bin\$n.dll"
$orig.Dispose()
$err=Get-Content "$n.log"|Where-Object {$_ -match 'error '};"$n $($err.Count)";
}





