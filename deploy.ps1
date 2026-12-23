param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Meteorfall Krumit's Tale",
    [switch]$Install,
    [switch]$SkipBuild
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (!(Test-Path -LiteralPath "$GameDir\BepInEx\core\BepInEx.dll")) { throw 'BepInEx 5 not found.' }
if (!(Test-Path -LiteralPath "$GameDir\krumit_Data\Managed\Assembly-CSharp.dll")) { throw 'Game assemblies not found.' }
if ((Get-FileHash -LiteralPath 'lib\prism.dll').Hash -ne 'ADBE41D4C01435B3093C57B72C3E337394348D7C40EC4D22B98D9E29CC149697') { throw 'Prism x64 DLL checksum mismatch.' }
if (!$SkipBuild) {
    dotnet build Krumit.Accessibility.csproj -c Release "-p:GameDir=$GameDir" -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw 'Mod build failed.' }
    dotnet build tests\Checks.csproj -c Release -p:UseSharedCompilation=false
    if ($LASTEXITCODE) { throw 'Test build failed.' }
    & '.\tests\bin\Release\net472\Checks.exe'
    if ($LASTEXITCODE) { throw 'Tests failed.' }
}
$stage = Join-Path $PSScriptRoot 'dist\BepInEx'
New-Item -ItemType Directory -Path "$stage\KrumitAccess","$stage\plugins" -Force | Out-Null
Copy-Item -LiteralPath 'lib\prism.dll','lib\NOTICE','lib\LICENSES' -Destination "$stage\KrumitAccess" -Recurse -Force
Copy-Item -LiteralPath 'bin\Release\net472\Krumit.Accessibility.dll' -Destination "$stage\plugins" -Force
Copy-Item -LiteralPath 'README.md' -Destination 'dist\README.md' -Force
Compress-Archive -LiteralPath 'dist\BepInEx','dist\README.md' -DestinationPath 'dist\Krumit.Accessibility-0.7.1-plugin.zip' -Force
if ($Install) {
    if (Get-Process -Name krumit -ErrorAction SilentlyContinue) { throw 'Exit Krumit before updating.' }
    $destination = Join-Path $GameDir 'BepInEx'
    New-Item -ItemType Directory -Path "$destination\plugins" -Force | Out-Null
    Copy-Item -LiteralPath "$stage\KrumitAccess" -Destination $destination -Recurse -Force
    Copy-Item -LiteralPath "$stage\plugins\Krumit.Accessibility.dll" -Destination "$destination\plugins" -Force
    foreach ($relative in @('KrumitAccess\prism.dll','plugins\Krumit.Accessibility.dll')) {
        if ((Get-FileHash -LiteralPath "$stage\$relative").Hash -ne (Get-FileHash -LiteralPath "$destination\$relative").Hash) { throw "Verification failed for $relative" }
        Write-Output "Installed and verified $relative"
    }
}
