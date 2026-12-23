param(
    [string]$LoaderZip = (Join-Path $PSScriptRoot '..\BepInEx_win_x64_5.4.23.5.zip'),
    [string]$DoorstopSource = (Join-Path $PSScriptRoot 'dist\vendor\UnityDoorstop-4.5.0-source.zip')
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Official files, never the contents of an installed game or a user's plugin folder.
# https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
# https://github.com/NeighTools/UnityDoorstop/archive/refs/tags/v4.5.0.zip
if ((Get-FileHash -LiteralPath $LoaderZip).Hash -ne '82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4') { throw 'Unexpected BepInEx archive' }
if ((Get-FileHash -LiteralPath $DoorstopSource).Hash -ne '7F0C963104AA08BF5FEFEF8FF85E7FECD8306838F5AF3101487D9DB4E9188D63') { throw 'Unexpected Doorstop source archive' }
$plugin = Join-Path $PSScriptRoot 'bin\Release\net472\Krumit.Accessibility.dll'
if ([Reflection.AssemblyName]::GetAssemblyName($plugin).Version.ToString(3) -ne '0.7.0') { throw 'Build 0.7.0 before packaging' }
if ((Get-FileHash -LiteralPath "$PSScriptRoot\lib\prism.dll").Hash -ne 'ADBE41D4C01435B3093C57B72C3E337394348D7C40EC4D22B98D9E29CC149697') { throw 'Unexpected Prism DLL' }
$target = Join-Path $PSScriptRoot 'dist\Krumit.Accessibility-0.7.0-win-x64.zip'
$files = [ordered]@{
    'README.md' = "$PSScriptRoot\README.md"
    'BepInEx/plugins/Krumit.Accessibility.dll' = $plugin
    'BepInEx/KrumitAccess/prism.dll' = "$PSScriptRoot\lib\prism.dll"
    'BepInEx/KrumitAccess/NOTICE' = "$PSScriptRoot\lib\NOTICE"
    'notices/UnityDoorstop-4.5.0-source.zip' = (Resolve-Path -LiteralPath $DoorstopSource).Path
}
foreach ($item in Get-ChildItem -LiteralPath "$PSScriptRoot\lib\LICENSES" -Recurse -File) {
    $relative = $item.FullName.Substring("$PSScriptRoot\lib\".Length).Replace('\','/')
    $files["BepInEx/KrumitAccess/$relative"] = $item.FullName
}
foreach ($name in 'BepInEx','BepInEx.Harmony','HarmonyX','cecil','MonoMod','UnityDoorstop') {
    $files["notices/$name-LICENSE.txt"] = "$PSScriptRoot\notices\$name-LICENSE.txt"
}
Copy-Item -LiteralPath $LoaderZip -Destination $target -Force
$zip = [IO.Compression.ZipFile]::Open($target, [IO.Compression.ZipArchiveMode]::Update)
try {
    foreach ($name in $files.Keys) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $files[$name], $name)
    }
} finally { $zip.Dispose() }

# Verify every payload byte, including the original loader files, after compression.
$base = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $LoaderZip).Path)
$zip = [IO.Compression.ZipFile]::OpenRead($target)
$sha = [Security.Cryptography.SHA256]::Create()
function Get-EntryDigest($entry) {
    $stream = $entry.Open()
    try { [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','') }
    finally { $stream.Dispose() }
}
try {
    if ($zip.Entries.Count -ne $base.Entries.Count + $files.Count) { throw 'Unexpected archive size' }
    foreach ($entry in $base.Entries) {
        if ((Get-EntryDigest $entry) -ne (Get-EntryDigest $zip.GetEntry($entry.FullName))) { throw "Changed $($entry.FullName)" }
    }
    foreach ($name in $files.Keys) {
        if ((Get-FileHash -LiteralPath $files[$name]).Hash -ne (Get-EntryDigest $zip.GetEntry($name))) { throw "Changed $name" }
    }
    Write-Output "Verified all $($zip.Entries.Count) files in $target"
} finally { $sha.Dispose(); $zip.Dispose(); $base.Dispose() }
(Get-FileHash -LiteralPath $target).Hash
