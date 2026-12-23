param([Parameter(Mandatory)][string]$TestDir)
$test=(Resolve-Path $TestDir).Path
$dest=Join-Path $PSScriptRoot 'bin'
New-Item $dest -ItemType Directory -Force|Out-Null
Add-Type -Path "$test\Libs\Mono.Cecil.dll"; function Read-ModModule($path){[Mono.Cecil.ModuleDefinition]::ReadModule($path)}; $ErrorActionPreference='Stop'; $base="$test\Unmodified"; $f=Get-Item "$base\SabersCore.dll"; $rp=[Mono.Cecil.ReaderParameters]::new()
$res=[Mono.Cecil.DefaultAssemblyResolver]::new()
foreach($folder in @("$test\Beat Saber_Data\Managed","$test\Libs","$test\Plugins",$base)){$res.AddSearchDirectory($folder)}
$rp.AssemblyResolver=$res
$m=[Mono.Cecil.ModuleDefinition]::ReadModule($f.FullName,$rp)
$fn=$m.GetType('SabersCore.Services.SaberFileManager').Methods |Where-Object {$_.Body.Instructions.Operand -contains 'saber2'}; $il=$fn.Body.GetILProcessor(); $ops=$fn.Body.Instructions; if($ops.Count -ne 7){throw 'unexpected'}; $ops[0].OpCode=[Mono.Cecil.Cil.OpCodes]::Ldc_I4_2; $ret=$ops[6]; foreach($op in @([Mono.Cecil.Cil.OpCodes]::Dup,[Mono.Cecil.Cil.OpCodes]::Ldc_I4_1)){ $il.InsertBefore($ret,$il.Create($op))};$il.InsertBefore($ret,$il.Create([Mono.Cecil.Cil.OpCodes]::Ldstr,'saber'));$il.InsertBefore($ret,$il.Create([Mono.Cecil.Cil.OpCodes]::Stelem_Ref));$m.Write("$dest\SabersCore.dll")
