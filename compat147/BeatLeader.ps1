param([Parameter(Mandatory)][string]$TestDir)
$test=(Resolve-Path $TestDir).Path
$dest=Join-Path $PSScriptRoot 'bin'
New-Item $dest -ItemType Directory -Force|Out-Null
Add-Type -Path "$test\Libs\Mono.Cecil.dll"; function Read-ModModule($path){[Mono.Cecil.ModuleDefinition]::ReadModule($path)}; $all=@{}; $types=@{}; foreach($f in Get-ChildItem "$test\Beat Saber_Data\Managed\*.dll"){try{$m=Read-ModModule $f.FullName; $all[$m.Assembly.Name.Name]=$m;foreach($t in $m.GetTypes()){$types[$t.FullName]=$m.Name}}catch{}};$ErrorActionPreference='Stop';$base="$test\Unmodified";$f=Get-Item "$dest\BeatLeader.stage1.dll";$rp=[Mono.Cecil.ReaderParameters]::new()
$res=[Mono.Cecil.DefaultAssemblyResolver]::new()
foreach($folder in @("$test\Beat Saber_Data\Managed","$test\Libs","$test\Plugins",$base)){$res.AddSearchDirectory($folder)}
$rp.AssemblyResolver=$res
$m=[Mono.Cecil.ModuleDefinition]::ReadModule($f.FullName,$rp)
$t=$all[($types['BeatmapLevel'] -replace '.dll$','')].GetType('BeatmapLevel')
foreach($method in $m.GetTypes().Methods){if(!$method.HasBody){continue};foreach($ins in @($method.Body.Instructions)){if($ins.Operand -notmatch 'BeatmapLevel::(GetEnvironmentName|GetDifficulties|GetCharacteristics)\('){continue}
$n=$ins.Operand.Name
$il=$method.Body.GetILProcessor()
if($n -eq 'GetEnvironmentName'){
if($ins.Previous.Operand.Name -ne 'difficulty'){throw 'unexpected'}
$k=$ins.Previous;1..3|ForEach-Object {$k.OpCode=[Mono.Cecil.Cil.OpCodes]::Nop;$k.Operand=$null;$k=$k.Previous}
}else{
$at=if($n -eq 'GetDifficulties'){$ins.Previous}else{$ins}
$il.InsertBefore($at,$il.Create([Mono.Cecil.Cil.OpCodes]::Ldc_I4_0))
}
$target=$t.Methods|Where-Object {$_.Name -eq $n -and ($n -ne 'GetEnvironmentName' -or $_.Parameters.Count -eq 1)}
$ins.Operand=$m.ImportReference($target)
}}
# The enum and the display name are now separate. Keep the recorder's string API.
$recorder=$m.GetType('BeatLeader.Installers.OnGameplayCoreInstaller')
$mode=$recorder.Methods | Where-Object Name -eq GetGameMode
foreach($scene in 'StandardLevelScenesTransitionSetupData','MultiplayerLevelScenesTransitionSetupData'){
    $calls=@($mode.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.DeclaringType.FullName -eq $scene -and
        $_.Operand.Name -eq 'get_gameMode' -and $_.Operand.ReturnType.FullName -eq 'System.String'
    })
    $type=$all[($types[$scene] -replace '\.dll$','')].GetType($scene)
    $getter=@($type.Methods | Where-Object {
        $_.Name -eq 'get_gameModeName' -and $_.ReturnType.FullName -eq 'System.String' -and !$_.HasParameters
    })
    if($calls.Count -ne 1 -or $getter.Count -ne 1){throw "Unexpected game mode API for $scene"}
    $calls[0].Operand=$m.ImportReference($getter[0])
}
$m.Write("$dest\BeatLeader.dll")
