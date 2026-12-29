# Windows PowerShell. Only run in a NEW, separate job folder.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][string]$Job,
 [Parameter(Mandatory)][string[]]$Ids,
 [string]$Project=(Get-Location).Path,
 [string]$Unity='D:\Unity 2020.3.48f1\Editor\Unity.exe'
)
$ErrorActionPreference='Stop'
$src=(Resolve-Path -LiteralPath $Project).Path
$base=[IO.Path]::GetFullPath($Job)
if($base.StartsWith($src.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase) -or (Test-Path -LiteralPath $base)){throw 'Choose a new job folder outside the Unity project.'}
if($Ids.Count -ne 8){throw 'Supply eight IDs in L1,L2,L3,L4,R1,R2,R3,R4 order.'}
if(!(Test-Path -LiteralPath $Unity -PathType Leaf)){throw 'Unity editor not found. Specify -Unity.'}
foreach($id in $Ids){
 if($id -notmatch '^enemy_[A-Za-z0-9_]+$'){throw "Invalid ID $id"}
 $path="$src\Assets\_Project\Art\SpineEnemies\$id"
 if(!(Test-Path -LiteralPath "$path\$($id)_SkeletonData.asset" -PathType Leaf)){throw "Missing imported Spine data for $id"}
}
$root="$base\Render"
$pose="$base\Poses"
New-Item -ItemType Directory -Path "$root\Assets\Editor",$pose | Out-Null
foreach($d in @('ProjectSettings','Packages')){Copy-Item -LiteralPath "$src\$d" -Destination $root -Recurse}
Copy-Item -LiteralPath "$src\Assets\Spine" -Destination "$root\Assets" -Recurse
foreach($id in ($Ids | Select-Object -Unique)){
 Copy-Item -LiteralPath "$src\Assets\_Project\Art\SpineEnemies\$id" -Destination "$root\Assets" -Recurse
}
Copy-Item -LiteralPath "$PSScriptRoot\CoverRender.cs" -Destination "$root\Assets\Editor"
$Ids | Set-Content -LiteralPath "$pose\roster.txt" -Encoding Ascii
$log="$base\Cover.log"
$argsList=@('-batchmode','-force-d3d11','-projectPath',('"'+$root+'"'),'-executeMethod','CoverRender.Run','-quit','-logFile',('"'+$log+'"'))
$p=Start-Process -FilePath $Unity -ArgumentList $argsList -WindowStyle Hidden -Wait -PassThru
if($p.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'Cover: DONE')){throw "Inspect $log"}
foreach($slot in @('L1','L2','L3','L4','R1','R2','R3','R4')){
 $count=@(Get-ChildItem -LiteralPath $pose -Filter "$slot-*.png").Count
 if(!$count){throw "Missing $slot poses. Check original animation names in $log."}
 Write-Output "$slot  $count"
}
Write-Output $pose
