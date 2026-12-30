<#
.SYNOPSIS
    SandDPI sürüm numarasını kaynak kod, manifest, Inno Setup betiği ve
    vitrin belgeleri genelinde güvenli ve kapsamlı biçimde senkronize eder.
    WinDivert gibi üçüncü taraf bağlantılara dokunmaz.

.EXAMPLE
    .\.github\scripts\sync-release.ps1 -Version 2.0.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^v?\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = 'Stop'

$cleanVer = $Version.TrimStart('v', 'V')
$fileVer = "$cleanVer.0"
$tag = "v$cleanVer"

$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Update-RegexPatternsInFile {
    param(
        [string]$RelativePath,
        [hashtable[]]$Replacements
    )

    $fullPath = Join-Path $repoRoot $RelativePath
    if (-not (Test-Path -LiteralPath $fullPath)) {
        Write-Warning "Dosya bulunamadı, atlanıyor: $RelativePath"
        return
    }

    $content = [System.IO.File]::ReadAllText($fullPath, $utf8NoBom)
    $updated = $content
    foreach ($rule in $Replacements) {
        $updated = [regex]::Replace($updated, $rule.Pattern, $rule.Replacement)
    }

    if ($updated -ne $content) {
        [System.IO.File]::WriteAllText($fullPath, $updated, $utf8NoBom)
        Write-Host "Güncellendi: $RelativePath" -ForegroundColor Green
    } else {
        Write-Host "Değişiklik yok: $RelativePath" -ForegroundColor DarkGray
    }
}

# 1. PE metadata (src/AssemblyInfo.cs)
Update-RegexPatternsInFile -RelativePath 'src\AssemblyInfo.cs' -Replacements @(
    @{ Pattern = '(AssemblyVersion\(")\d+\.\d+\.\d+\.\d+("\))'; Replacement = "`${1}$fileVer`${2}" },
    @{ Pattern = '(AssemblyFileVersion\(")\d+\.\d+\.\d+\.\d+("\))'; Replacement = "`${1}$fileVer`${2}" },
    @{ Pattern = '(AssemblyInformationalVersion\(")\d+\.\d+\.\d+("\))'; Replacement = "`${1}$cleanVer`${2}" }
)

# 2. Windows manifest (src/app.manifest)
Update-RegexPatternsInFile -RelativePath 'src\app.manifest' -Replacements @(
    @{ Pattern = '(<assemblyIdentity\s+version=")\d+\.\d+\.\d+\.\d+(")'; Replacement = "`${1}$fileVer`${2}" }
)

# 3. Uygulama sürüm sabiti (src/NetworkTools.cs)
Update-RegexPatternsInFile -RelativePath 'src\NetworkTools.cs' -Replacements @(
    @{ Pattern = '(public\s+const\s+string\s+CurrentVersion\s*=\s*")\d+\.\d+\.\d+(")'; Replacement = "`${1}$cleanVer`${2}" }
)

# 4. Inno Setup kurulum betiği (installer/SandDPI.iss)
Update-RegexPatternsInFile -RelativePath 'installer\SandDPI.iss' -Replacements @(
    @{ Pattern = '(#define\s+MyAppVersion\s+")\d+\.\d+\.\d+(")'; Replacement = "`${1}$cleanVer`${2}" }
)

# 5. README.md ve README.en.md — yalnızca SandDPI bağlantıları/referansları (WinDivert URL'lerine DOKUNMA!)
$readmeRules = @(
    @{ Pattern = '(SandDPI-)v\d+\.\d+\.\d+(-win64\.zip|-setup\.exe)'; Replacement = "`${1}$tag`${2}" },
    @{ Pattern = '(/SandL0J/SandDPI/releases/tag/)v\d+\.\d+\.\d+'; Replacement = "`${1}$tag" },
    @{ Pattern = '(SandDPI\s+)v\d+\.\d+\.\d+'; Replacement = "`${1}$tag" }
)
Update-RegexPatternsInFile -RelativePath 'README.md' -Replacements $readmeRules
Update-RegexPatternsInFile -RelativePath 'README.en.md' -Replacements $readmeRules

# 6. Vitrin SVG rozeti (docs/assets/download.svg)
Update-RegexPatternsInFile -RelativePath 'docs\assets\download.svg' -Replacements @(
    @{ Pattern = '(>)v\d+\.\d+\.\d+(\s*·\s*Windows)'; Replacement = "`${1}$tag`${2}" }
)

# 7. GitHub Pages vitrini (docs/index.html) — yalnızca SandDPI sürüm etiketleri ve indirme bağlantıları
#    (SHA-256 değerleri deterministik olmayan yerel derlemelerden yazılmaz; kaynak GitHub Release SHA256SUMS.txt dosyasıdır.)
Update-RegexPatternsInFile -RelativePath 'docs\index.html' -Replacements @(
    @{ Pattern = '(SandDPI\s+)v\d+\.\d+\.\d+'; Replacement = "`${1}$tag" },
    @{ Pattern = '(<span\s+class="brand-ver">)v\d+\.\d+\.\d+(</span>)'; Replacement = "`${1}$tag`${2}" },
    @{ Pattern = '(SandDPI-)v\d+\.\d+\.\d+(-win64\.zip|-setup\.exe)'; Replacement = "`${1}$tag`${2}" },
    @{ Pattern = '(/SandL0J/SandDPI/releases/tag/)v\d+\.\d+\.\d+'; Replacement = "`${1}$tag" },
    @{ Pattern = '(<span>)v\d+\.\d+\.\d+(\s+Yayında)'; Replacement = "`${1}$tag`${2}" },
    @{ Pattern = '(?<=\s|>)v\d+\.\d+\.\d+(\s+İndir)'; Replacement = "$tag`${1}" },
    @{ Pattern = '(>)v\d+\.\d+\.\d+(\s+Sürümü</a>)'; Replacement = "`${1}$tag`${2}" },
    @{ Pattern = '(\()v\d+\.\d+\.\d+(\s*•)'; Replacement = "`${1}$tag`${2}" }
)

Write-Host "`nTamamlandı ($tag)! Yeni sürüm notlarını CHANGELOG.md içine eklemeyi unutmayın." -ForegroundColor Yellow
