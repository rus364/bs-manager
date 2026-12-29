param([Parameter(Mandatory)][string]$GameDir,[Parameter(Mandatory)][string]$Compiler)
$ErrorActionPreference='Stop'
$md=Join-Path $GameDir 'Beat Saber_Data/Managed'
$refs='mscorlib','netstandard','System','System.Core','IPA.Loader','UnityEngine.CoreModule','UnityEngine.XRModule','UnityEngine.PhysicsModule','UnityEngine.AudioModule','Main','GameplayCore','BeatmapCore','HMLib','Zenject'|Where-Object {Test-Path "$md/$_.dll"}|ForEach-Object {"/reference:$md/$_.dll"}
foreach($id in 'LocalSteampunk','LocalCutFX'){
 $d="$PSScriptRoot/$id"
 $cs=(Get-ChildItem -LiteralPath $d -Filter '*.cs').FullName
 & $Compiler /nologo /noconfig /nostdlib+ /target:library /optimize+ /deterministic "/reference:$GameDir/Libs/0Harmony.dll" "/out:$d/$id.dll" "/resource:$d/manifest.json,$id.manifest.json" $refs $cs
 if($LASTEXITCODE){throw "Build failed $id"}
}
