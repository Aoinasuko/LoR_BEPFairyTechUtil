[CmdletBinding()]
param([string]$GamePath, [string]$HermesPath, [ValidateSet('Debug','Release')][string]$Configuration='Release')
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
$buildArgs = @('build', (Join-Path $repo 'BEPFTU.sln'), '-c', $Configuration, '--nologo')
if ($GamePath) { $buildArgs += "-p:GamePath=$GamePath" }
if ($HermesPath) { $buildArgs += "-p:HermesPath=$HermesPath" }
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)" }

$dist = Join-Path $repo 'dist'
$name = 'B.E.P Fairy Tech Util'
$package = Join-Path $dist $name
$staging = Join-Path $dist ('.build-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $staging -Force | Out-Null
function Add-PackageFile([string]$Source,[string]$Relative) {
    $target = Join-Path $staging $Relative
    if (Test-Path -LiteralPath $target) { throw "Duplicate package file: $Relative" }
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
    Copy-Item -LiteralPath $Source -Destination $target
}
function Remove-GeneratedDirectory([string]$Path) {
    $full = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($full) -ne [IO.Path]::GetFullPath($dist)) { throw "Unexpected output path $full" }
    Remove-Item -LiteralPath $full -Force -Recurse
}
try {
    $metadata = Join-Path $repo 'Package'
    foreach ($file in Get-ChildItem -LiteralPath $metadata -Recurse -File) {
        Add-PackageFile $file.FullName $file.FullName.Substring($metadata.Length + 1)
    }
    $manifest = [xml][IO.File]::ReadAllText((Join-Path $metadata 'BEPFTU.Base/Features.xml'))
    foreach ($f in $manifest.Features.Feature) {
        $module = Join-Path $repo "Modules\$($f.id)"
        $relative = if ($f.id -eq 'Base') { 'Assemblies\HermesAssemblies' } else { "Features\$($f.id)" }
        Add-PackageFile (Join-Path $module "bin\$Configuration\net48\$($f.dll)") "$relative\$($f.dll)"
        if ($f.id -eq 'Record') {
            Add-PackageFile (Join-Path $repo "Build\RecordEncoder\bin\$Configuration\net48\RecordEncoder.exe") "$relative\RecordEncoder.exe"
        }
        if ($f.id -eq 'SimulationBattle') {
            $worker = Join-Path $repo 'Build\PrepareWorker'
            foreach ($file in 'PrepareWorker.exe','Mono.Cecil.dll') {
                Add-PackageFile (Join-Path $worker "bin\$Configuration\net48\$file") "$relative\Worker\$file"
            }
            Add-PackageFile (Join-Path $worker 'Cecil-LICENSE.txt') "$relative\Worker\Cecil-LICENSE.txt"
        }
        $assets = Join-Path $module 'Assets'
        if (Test-Path -LiteralPath $assets) {
            foreach ($file in Get-ChildItem -LiteralPath $assets -Recurse -File) {
                $relative = $file.FullName.Substring($assets.Length + 1)
                Add-PackageFile $file.FullName $relative
            }
        }
    }
    if (!(Test-Path -LiteralPath $package)) {
        [IO.Directory]::Move($staging, $package)
    } else {
        $priorManifest = Join-Path $package 'StageModInfo.xml'
        if (!(Test-Path -LiteralPath $priorManifest) -or ([xml][IO.File]::ReadAllText($priorManifest)).NormalInvitation.Workshop.ID -ne 'bep.fairytechutil') { throw "Unexpected existing folder: $package" }

        # On Windows a compiler or a viewer can keep an unchanged child open, preventing
        # renaming the whole package. Replace changed files individually and retain undo copies.
        $previous = Join-Path $dist ('.previous-' + [guid]::NewGuid().ToString('N'))
        [IO.Directory]::CreateDirectory($previous) | Out-Null
        $added = New-Object 'System.Collections.Generic.List[string]'
        $recoverable = $true
        try {
            $existing = @(Get-ChildItem -LiteralPath $package -File -Recurse)
            $files = @(Get-ChildItem -LiteralPath $staging -File -Recurse)
            $included = @{}
            foreach ($file in $files) {
                $relative = $file.FullName.Substring($staging.Length + 1)
                $included[$relative] = $true
                $destination = Join-Path $package $relative
                if ([IO.File]::Exists($destination)) {
                    if ($file.Length -eq ([IO.FileInfo]$destination).Length -and
                        (Get-FileHash -LiteralPath $file.FullName).Hash -eq (Get-FileHash -LiteralPath $destination).Hash) { continue }
                    $backup = Join-Path $previous $relative
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($backup)) | Out-Null
                    [IO.File]::Replace($file.FullName, $destination, $backup)
                } else {
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
                    [IO.File]::Move($file.FullName, $destination)
                    $added.Add($destination)
                }
            }
            foreach ($file in $existing) {
                $relative = $file.FullName.Substring($package.Length + 1)
                if ($included.ContainsKey($relative)) { continue }
                $backup = Join-Path $previous $relative
                [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($backup)) | Out-Null
                [IO.File]::Move($file.FullName, $backup)
            }
        } catch {
            $recoverable = $false
            foreach ($file in $added) { [IO.File]::Delete($file) }
            foreach ($file in Get-ChildItem -LiteralPath $previous -Recurse -File) {
                [IO.File]::Copy($file.FullName, (Join-Path $package $file.FullName.Substring($previous.Length + 1)), $true)
            }
            $recoverable = $true
            throw
        } finally {
            if ($recoverable) { Remove-GeneratedDirectory $previous }
        }
        # Retire empty config directories after all file changes have committed.
        foreach ($dir in Get-ChildItem -LiteralPath $package -Recurse -Directory | Sort-Object { $_.FullName.Length } -Descending) {
            if ($dir.GetFileSystemInfos().Length -eq 0) { [IO.Directory]::Delete($dir.FullName) }
        }
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = Join-Path $dist "$name.zip"
    $pending = "$zip.$([guid]::NewGuid().ToString('N')).tmp"
    try {
        [IO.Compression.ZipFile]::CreateFromDirectory($package, $pending, [IO.Compression.CompressionLevel]::Optimal, $true)
        if (Test-Path -LiteralPath $zip) { [IO.File]::Replace($pending, $zip, "$pending.bak"); [IO.File]::Delete("$pending.bak") }
        else { [IO.File]::Move($pending, $zip) }
    }
    finally { if (Test-Path -LiteralPath $pending) { [IO.File]::Delete($pending) } }
    Write-Output $zip
}
finally { if (Test-Path -LiteralPath $staging) { Remove-GeneratedDirectory $staging } }
