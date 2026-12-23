param([Parameter(Mandatory)][string]$Unity,[Parameter(Mandatory)][string]$Output,[switch]$QA,[string]$ShaderCache)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot/.."
if (git status --porcelain -- GamoraProject Tools) {throw 'Commit changes before building'}
$rev=git rev-parse HEAD
if (!$rev) {throw 'Missing Git revision'}
if (Test-Path $Output) {throw 'Choose a new output directory'}
$root=(New-Item -ItemType Directory -Path $Output).FullName
git archive --format=tar -o "$root/source.tar" $rev GamoraProject
if ($LASTEXITCODE) {throw 'Export failed'}
tar -xf "$root/source.tar" -C $root
if ($LASTEXITCODE) {throw 'Extraction failed'}
$project="$root/GamoraProject"
if ($ShaderCache) {
 $null=New-Item -ItemType Directory "$project/Library"
 Copy-Item -LiteralPath $ShaderCache -Destination "$project/Library/ShaderCache" -Recurse
}
if ($QA) {
 Copy-Item "$PSScriptRoot/FinaleTest.cs" "$project/Assets/FinaleTest.cs"
 $settings="$project/ProjectSettings/ProjectSettings.asset"
 $raw=Get-Content $settings -Raw
 if (!$raw.Contains('productName: GamoraProject')) {throw 'Check QA profile isolation'}
 $raw.Replace('productName: GamoraProject','productName: LastSignalQA020') | Set-Content $settings -Encoding utf8
}
$null=New-Item -ItemType Directory "$root/Player"
$rev | Set-Content "$root/revision.txt"
$process=Start-Process -FilePath $Unity -WindowStyle Hidden -PassThru -ArgumentList "-batchmode -quit -force-d3d11 -projectPath ""$project"" -buildTarget Win64 -buildWindows64Player ""$root/Player/LastSignal.exe"" -logFile ""$root/build.log"""
$process.WaitForExit()
if ($process.ExitCode -or !(Test-Path "$root/Player/LastSignal.exe")) {throw "Unity build failed. See $root/build.log"}
if (!(Select-String -Path "$root/build.log" -SimpleMatch -Pattern "6000.6.8f1" -Quiet)) {throw 'Check editor version'}
Get-ChildItem "$root/Player" -File -Recurse | Get-FileHash | Export-Csv "$root/hashes.csv" -NoTypeInformation
if (!$QA) { & "$PSScriptRoot/Verify.ps1" -Player "$root/Player" }
if ($QA) {
 $p=Start-Process "$root/Player/LastSignal.exe" -WindowStyle Hidden -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile ""$root/story.log"""
 if (!$p.WaitForExit(600000)) { $p.Kill(); throw 'QA timeout' }
 if ($p.ExitCode -or !(Select-String -Path "$root/story.log" -SimpleMatch -Pattern 'QA STORY COMPLETE' -Quiet) -or (Select-String -Path "$root/story.log" -Pattern 'QA FAIL|QA .* False|Exception:|CollisionMeshData|has been stripped' -Quiet)) {throw "QA failed. See $root/story.log"}
}
