param([string]$Player)
$ErrorActionPreference = 'Stop'
$assets = Join-Path $PSScriptRoot '../GamoraProject/Assets'
function Assert-Condition($condition, $label) {
 if (!$condition) { throw "FAIL $label" }
 Write-Output "PASS $label"
}
$world = "$assets/Madusha/Scripts/World"
foreach ($pair in @(@('TunerAssist','f9Key'),@('MadushaMainMenu','f8Key'),@('Benchmark','run_benchmark'))) {
 $source = Get-Content "$world/$($pair[0]).cs" -Raw
 $retail = $source -replace '(?ms)^#if UNITY_EDITOR \|\| DEVELOPMENT_BUILD\r?\n.*?^#endif',''
 Assert-Condition ($retail -notmatch $pair[1]) "Retail excludes $($pair[1])"
}
$props="$assets/Madusha/Resources/MadushaWorld/TowerProps"
foreach($name in 'SandbagWall','CableReel','Floodlight','FuelDrum','FuelDrumOlive','WarningSign') {
 Assert-Condition (Select-String "$props/$name.fbx.meta" -Quiet -Pattern '^\s+isReadable: 1$') "$name runtime collider input"
}
$urp=Get-Content "$assets/Settings/UniversalRenderPipelineGlobalSettings.asset" -Raw
Assert-Condition ($urp.Contains('m_StripUnusedPostProcessingVariantsAndResources: 0') -and $urp -notmatch 'm_StripUnusedPostProcessing\w+: 1') 'Post-process resources retained'
Assert-Condition (!(Test-Path "$assets/FinaleTest.cs")) 'QA driver outside retail project'
if ($Player) {
 $managed=Join-Path $Player 'LastSignal_Data/Managed/Assembly-CSharp.dll'
 $bytes=[System.IO.File]::ReadAllBytes((Resolve-Path $managed).Path)
 $ascii=[Text.Encoding]::ASCII.GetString($bytes)
 $wide=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
 Assert-Condition ($ascii.Contains('RescueFlow') -and !$ascii.Contains('FinaleTest')) 'Retail assembly contains story and excludes QA'
 Assert-Condition (!$ascii.Contains('get_f9Key') -and !$wide.Contains('Tower items added')) 'No F9 item grant'
 Assert-Condition (!$ascii.Contains('StartFromMenu') -and !$wide.Contains('run_benchmark')) 'No benchmark trigger'
}
