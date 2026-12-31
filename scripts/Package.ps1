param([Parameter(Mandatory=$true)][string]$Notes)
$ErrorActionPreference = 'Stop'
if ($Notes.Length -gt 1500 -or [String]::IsNullOrWhiteSpace($Notes)) {throw 'Provide short release notes.'}
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'Build.ps1')
$app = Join-Path $root 'dist\WeekJi\App\WeekJi.exe'
$version = [Reflection.AssemblyName]::GetAssemblyName($app).Version.ToString(3)
$folder = Join-Path $root 'downloads'
New-Item -ItemType Directory -Path $folder -Force | Out-Null
$zip = Join-Path $folder "WeekJi-Offline-$version-Windows.zip"
$temp = Join-Path $folder ("pack-"+[Guid]::NewGuid().ToString('N')+".tmp")
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
# Only ship this allowlist. Data, backups and updater scratch files stay on the PC.
$bundle = [IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($rel in @('App/WeekJi.exe','README.md','README_EN.md','LICENSE','InstallShortcuts.ps1','assets/desktop.png','assets/new-task.png')) {
        $file = Join-Path (Join-Path $root 'dist\WeekJi') $rel
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($bundle,$file,("WeekJi/"+$rel))
    }
} finally {$bundle.Dispose()}
Move-Item -LiteralPath $temp -Destination $zip -Force
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash
[IO.File]::WriteAllText((Join-Path $folder 'stable.txt'),"$version`n$hash`n$Notes`n",[Text.UTF8Encoding]::new($false))
Write-Output "Verified package ready: $zip"
