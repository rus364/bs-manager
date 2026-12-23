#requires -Version 7.0
[CmdletBinding()]
param(
    [string]$GameDir = 'C:\Games\BSManager\BSInstances\1.47.0',
    [Parameter(Mandatory)] [string]$Compiler,
    [switch]$RebuildReferences
)
$ErrorActionPreference='Stop'
$managed=Join-Path $GameDir 'Beat Saber_Data\Managed'
if ((Get-Content -Raw "$GameDir\BeatSaberVersion.txt").Trim() -ne '1.47.0_38915') { throw 'Expected Beat Saber 1.47.0_38915' }
$Compiler=(Get-Item -LiteralPath $Compiler).FullName
$cache="$PSScriptRoot\obj"
$dest="$PSScriptRoot\bin\Plugins"
New-Item -ItemType Directory -Path $cache,$dest -Force | Out-Null
Add-Type -Path "$GameDir\Libs\Mono.Cecil.dll"
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$rp=[Mono.Cecil.ReaderParameters]::new()
$rp.AssemblyResolver=$resolver
$refs=@{}
foreach ($dir in @("$GameDir\Plugins","$GameDir\Libs",$managed)) {
  $resolver.AddSearchDirectory($dir)
  foreach ($f in Get-ChildItem -LiteralPath $dir -File -Filter *.dll) {
    if ($f.BaseName -in 'MultiplayerCore','BeatTogether') { continue }
    try { $name=[Reflection.AssemblyName]::GetAssemblyName($f.FullName).Name } catch { continue }
    $refs[$name]=$f.FullName
  }
}
# Reference copies only. No game, mod or platform assembly is overwritten.
foreach ($name in @('BeatSaber.Multiplayer.Core','BGNetCore','Main','Networking','Networking.NetworkPlayerEntitlementsChecker',
 'GameInit','DataModels','PlatformUserModel','HMUI','BeatSaber.ViewSystem','BeatmapCore','GameplayCore','Core','BGLib.AppFlow','OculusStudios.Platform.Core','Ignorance')) {
  if (!$refs.ContainsKey($name)) {continue}
  $target="$cache\$name.dll"
  if ($RebuildReferences -or !(Test-Path $target) -or (Get-Item $refs[$name]).LastWriteTimeUtc -gt (Get-Item $target).LastWriteTimeUtc) {
    $m=[Mono.Cecil.ModuleDefinition]::ReadModule($refs[$name],$rp)
    try {
      foreach($t in $m.GetTypes()) {
        if ($t.Name -eq '<Module>') {continue}
        if ($t.IsNested) {$t.IsNestedPublic=$true} else {$t.IsPublic=$true}
        foreach ($a in $t.Methods) {
          if (!$a.IsRuntimeSpecialName -and !($a.IsFamily -and $a.Name -in 'DidActivate','DidDeactivate','BackButtonWasPressed','Reinitialize','SelectionDidChange','HighlightDidChange','WasPreparedForReuse','LoadResourcesBeforeInstallAsync')) {$a.IsPublic=$true}
        }
        foreach ($a in $t.Fields) {
          if ($a.Name -notin $t.Events.Name) {$a.IsPublic=$true; $a.IsInitOnly=$false}
        }
      }
      $m.Write($target)
    } finally { $m.Dispose() }
  }
  $refs[$name]=$target
}
$resolver.Dispose()
$projects=@("MultiplayerCore","BeatTogether")
foreach($project in $projects){
  $src="$PSScriptRoot\src\$project\$project"
  $file="$dest\$project.dll"
  $metadata=Get-Content -Raw "$src\manifest.json"|ConvertFrom-Json
  $version=$metadata.version.Split('+')[0]
  "[assembly:System.Reflection.AssemblyVersion(`"$version.0`")]`n[assembly:System.Reflection.AssemblyInformationalVersion(`"$($metadata.version)`")]"|Set-Content "$cache\$project.cs" -Encoding utf8NoBOM
  $opts=@('/nostdlib+','/target:library','/optimize+','/unsafe+','/langversion:latest','/nullable:enable','/deterministic+','/define:RELEASE,LATEST,V1_47_0','/warn:4',"/out:`"$file`"","/pathmap:`"$PSScriptRoot`"=source")
  foreach($key in ($refs.Keys |Sort-Object)) {$opts+='/reference:"'+$refs[$key]+'"'}
  if ($project -ne 'MultiplayerCore') {$opts+='/reference:"'+$dest+'\MultiplayerCore.dll"'}
  foreach ($resource in Get-ChildItem -Path "$src\*" -File -Recurse -Include manifest.json,*.bsml,*.png | Sort-Object FullName){
    $opts+='/resource:"'+$resource.FullName+'",'+$project+'.'+$resource.FullName.Substring($src.Length+1).Replace('\','.')
  }
  $opts+='"'+$cache+'\'+$project+'.cs"'
  $opts+=Get-ChildItem -Path $src -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } | Where-Object Name -notin "PlatformAuthenticationTokenProviderPatch.cs","GraphAPIClientPatch.cs","LoggingPatch.cs","MultiplayerStatusModelPatch.cs" | Sort-Object FullName |ForEach-Object {'"'+$_.FullName+'"'}
  $opts | Set-Content "$cache\$project.rsp" -Encoding utf8NoBOM
  & $Compiler /noconfig /nologo ("@"+$cache+"\$project.rsp") > "$cache\$project.log"
  if ($LASTEXITCODE -ne 0) { Get-Content "$cache\$project.log" |Where-Object {$_ -match 'error '}; throw "Build failed for $project" }
  "$project $($metadata.version) $( (Get-FileHash $file).Hash )"
}
