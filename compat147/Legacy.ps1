param([Parameter(Mandatory)][string]$TestDir,[switch]$WithoutBetterSongList)
$test=(Resolve-Path $TestDir).Path
$dest=Join-Path $PSScriptRoot 'bin'
New-Item $dest -ItemType Directory -Force|Out-Null
Add-Type -Path "$test\Libs\Mono.Cecil.dll"; function Read-ModModule($path){[Mono.Cecil.ModuleDefinition]::ReadModule($path)}; $all=@{}; $types=@{}; foreach($f in Get-ChildItem "$test\Beat Saber_Data\Managed\*.dll"){try{$m=Read-ModModule $f.FullName; $all[$m.Assembly.Name.Name]=$m;foreach($t in $m.GetTypes()){$types[$t.FullName]=$m.Name}}catch{}};$ErrorActionPreference='Stop'
$base="$test\Unmodified"
foreach($f in Get-ChildItem "$base\*.dll"){
if($f.BaseName -notin 'Tweaks55','SliceDetails','BeatSaverDownloader','CustomWalls','BeatLeader'){continue}
$rp=[Mono.Cecil.ReaderParameters]::new()
$res=[Mono.Cecil.DefaultAssemblyResolver]::new()
foreach($folder in @("$test\Beat Saber_Data\Managed","$test\Libs","$test\Plugins",$base)){$res.AddSearchDirectory($folder)}
$rp.AssemblyResolver=$res
$m=[Mono.Cecil.ModuleDefinition]::ReadModule($f.FullName,$rp)
$count=0
foreach($t in @($m.GetTypeReferences())){
if(!$all.ContainsKey($t.Scope.Name) -or $all[$t.Scope.Name].GetType($t.FullName) -or $t.Scope.Name -match '^(System|mscorlib|netstandard|UnityEngine)' -or $t.IsNested -and $t.Name -notmatch '^LevelEnd'){continue}
$name=$t.FullName
if($t.Name -match 'ScenesTransitionSetupDataSO$'){$name=$t.Name -replace 'SO$',''}
if($t.Name -in 'HapticPresetSO','HapticFeedbackManager'){$name='BeatSaber.Haptics.'+$t.Name}
if($t.Name -match '^LevelEnd(Action|StateType)$'){$name='LevelCompletionResultsBase/'+$t.Name}
if(!$types[$name]){continue}
$target=$all[($types[$name] -replace '\.dll$','')].GetType($name)
$import=$m.ImportReference($target)
$t.DeclaringType=$import.DeclaringType
$t.Namespace=$import.Namespace
$t.Name=$import.Name
if(!$import.IsNested){$t.Scope=$import.Scope}
$count++
}
# Harmony enumerates all types even when the optional filter is never registered.
# Only omit the BetterSongList adapter for builds explicitly targeting its absence.
if ($WithoutBetterSongList -and $f.BaseName -eq 'BeatSaverDownloader') {
    $filter=$m.GetType('BeatSaverDownloader.Bookmarks.BookmarksFilter')
    $register=$m.GetType('BeatSaverDownloader.Plugin').Methods | Where-Object Name -eq RegisterBookmarksFilter
    if (!$filter -or !$register -or $register.ReturnType.FullName -ne 'System.Void') {throw 'Unsupported bookmarks adapter'}
    $register.Body=[Mono.Cecil.Cil.MethodBody]::new($register)
    $register.Body.GetILProcessor().Emit([Mono.Cecil.Cil.OpCodes]::Ret)
    [void]$m.Types.Remove($filter)
    $ref=$m.AssemblyReferences | Where-Object Name -eq BetterSongList
    if ($ref) {[void]$m.AssemblyReferences.Remove($ref)}
    $count++
}
if($count -gt 0){
$out=if($f.BaseName -eq 'BeatLeader'){'BeatLeader.stage1.dll'}else{$f.Name}
$m.Write("$dest\$out"); "$($f.Name) $count"}
}
