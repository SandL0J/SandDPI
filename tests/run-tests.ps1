param(
    [switch]$Offline,
    [switch]$Headless,
    [string]$WinDivertDir = ""
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "csc.exe not found at: $csc"
}

$tmpDir = Join-Path $env:TEMP ('SandDPI_Tests_' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tmpDir -Force | Out-Null

try {
    # Compile all src/*.cs together with tests\SandDPI.Tests.cs, using TestRunner as entry point
    $sources = @(
        Get-ChildItem -Path (Join-Path $repoRoot 'src') -Filter '*.cs' -File |
            Sort-Object Name |
            ForEach-Object { $_.FullName }
    )
    $sources += (Join-Path $PSScriptRoot 'SandDPI.Tests.cs')

    $testExe = Join-Path $tmpDir 'SandDPI.Tests.exe'
    & $csc /nologo /target:exe /platform:x64 /optimize+ /utf8output /main:SandDPI.Tests.TestRunner `
        /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
        /r:System.ServiceProcess.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
        /r:System.Runtime.Serialization.dll `
        /out:$testExe @sources
    if ($LASTEXITCODE -ne 0) {
        throw "Test compilation failed with exit code $LASTEXITCODE"
    }

    # Resolve x64 WinDivert.dll so native filter compilation test runs when available
    $wdDll = $null
    $explicitWd = -not [string]::IsNullOrWhiteSpace($WinDivertDir)
    $searchDirs = @()
    if ($explicitWd) {
        $searchDirs += $WinDivertDir.Trim()
    } else {
        if (-not [string]::IsNullOrWhiteSpace($env:SANDDPI_WINDIVERT_DIR)) {
            $searchDirs += $env:SANDDPI_WINDIVERT_DIR.Trim()
        }
        $searchDirs += $repoRoot
    }

    foreach ($candidate in $searchDirs) {
        if ([string]::IsNullOrWhiteSpace($candidate)) { continue }
        $probe = if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            $candidate
        } else {
            Join-Path $candidate 'WinDivert.dll'
        }
        if (Test-Path -LiteralPath $probe -PathType Leaf) {
            $wdDll = $probe
            break
        }
    }

    if ($wdDll) {
        Copy-Item -LiteralPath $wdDll -Destination (Join-Path $tmpDir 'WinDivert.dll') -Force
    } elseif ($explicitWd) {
        throw "WinDivert.dll was not found under specified -WinDivertDir: $WinDivertDir"
    }

    $runArgs = @($repoRoot)
    if ($Offline) { $runArgs += '--offline' }
    if ($Headless) { $runArgs += '--headless' }
    & $testExe @runArgs
    exit $LASTEXITCODE
}
finally {
    Remove-Item -LiteralPath $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
}
