param([string]$OutputPath = 'artifacts/slambook-staging-source.zip')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$target = [IO.Path]::GetFullPath((Join-Path $projectRoot $OutputPath))
if (-not $target.StartsWith($projectRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The source archive must stay inside the project directory.'
}
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
$stream = [IO.File]::Open($target, [IO.FileMode]::Create)
$zip = New-Object IO.Compression.ZipArchive($stream, [IO.Compression.ZipArchiveMode]::Create, $false)
function Add-SourceFile([string]$path) {
    $relative = $path.Substring($projectRoot.Length + 1).Replace('\', '/')
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $path, $relative, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
}
function Add-SourceDirectory([string]$directory) {
    foreach ($entry in Get-ChildItem -LiteralPath $directory -Force) {
        if ($entry.PSIsContainer) {
            if ($entry.Name -notin @('node_modules', '.next', 'bin', 'obj', '.git', '.tools', 'artifacts')) { Add-SourceDirectory $entry.FullName }
        } elseif (($entry.Name -notlike '.env*' -or $entry.Name -eq '.env.example') -and
            ($entry.Name -notlike 'appsettings.*.json' -or $entry.Name -like '*.example.json') -and
            $entry.Extension -notin @('.tsbuildinfo', '.pfx', '.p12', '.key', '.pem')) { Add-SourceFile $entry.FullName }
    }
}
try {
    foreach ($file in @('Dockerfile', '.dockerignore', '.gitignore', '.nvmrc', 'render.yaml', 'compose.yaml', 'global.json', 'README.md', '.env.example')) {
        Add-SourceFile (Join-Path $projectRoot $file)
    }
    foreach ($directory in @('api', 'web', 'deploy', 'docs', '.github', '.config')) { Add-SourceDirectory (Join-Path $projectRoot $directory) }
} finally { $zip.Dispose(); $stream.Dispose() }
Write-Output "Created $target"
Get-FileHash -LiteralPath $target -Algorithm SHA256 | Select-Object Hash
