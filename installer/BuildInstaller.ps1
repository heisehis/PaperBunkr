# Builds the Paperbunkr installer (P7, docs/paperbunkr-todo.md).
#
# Two steps: publish the App project self-contained for win-x64, then hand that output to Inno
# Setup 6. Modeled on _reference/ComicRackCE/BuildInstaller.ps1's shape (locate ISCC.exe, derive a
# version string, invoke the compiler with /D params) but adapted - there's no CE-style
# CurrentCommit.txt here; the project version plus a local build identity is used instead.
#
# Usage: pwsh installer\BuildInstaller.ps1 [-Version "1.2.3-beta"]
# Requires Inno Setup 6 (https://jrsoftware.org/isdl.php) installed at one of the usual locations.

param(
    [string]$Version
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$installerDir = $PSScriptRoot
. (Join-Path $installerDir 'InstallerBuild.ps1')
$projectPath = Join-Path $repoRoot 'src\Paperbunkr.App\Paperbunkr.App.csproj'

# Some automation hosts filter the normal Windows OS environment variable. Native AOT's
# cross-OS guard reads that MSBuild property rather than detecting the actual host itself.
if ([Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT -and [string]::IsNullOrWhiteSpace($env:OS)) {
    $env:OS = 'Windows_NT'
}

# Require the .NET SDK before doing anything else - the publish step below needs it, and a missing
# 'dotnet' otherwise fails deep in the script with a less obvious message.
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Error "The .NET SDK ('dotnet') was not found on PATH. Install it from https://dotnet.microsoft.com/download"
    exit 1
}

# Locate Inno Setup 6.
$innoSetupCandidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)
$innoSetupPath = $innoSetupCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $innoSetupPath) {
    Write-Error "Inno Setup 6 is not installed in any of the expected locations: $($innoSetupCandidates -join ', '). Install it from https://jrsoftware.org/isdl.php"
    exit 1
}

# Derive a version string if the caller didn't pass one. Fall back to "dev" when git isn't
# available or this isn't a git checkout (CI/container builds), rather than aborting.
if (-not $Version) {
    $shortCommit = "dev"
    try {
        $gitHash = (git -C $repoRoot rev-parse --short HEAD 2>$null)
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($gitHash)) {
            $shortCommit = $gitHash.Trim()
        }
    } catch {
        # git not on PATH - keep the "dev" fallback.
    }
    $buildIdentity = $shortCommit
}

# Inno's VersionInfoVersion (the setup exe's own VS_FIXEDFILEINFO resource) needs a pure
# numeric x.y.z.w. Both numeric and display identities come from the app project;
# explicit release inputs must agree before any publish output is cleared.
$installerVersion = Get-InstallerVersion -ProjectPath $projectPath -RequestedVersion $Version -BuildIdentity $buildIdentity
$Version = $installerVersion.Display
$VersionNumeric = $installerVersion.Numeric

Write-Output "Building Paperbunkr installer version $Version (file-version resource $VersionNumeric)"

# Publish self-contained win-x64 - bundles the project's runtime, so the installer needs no
# prerequisite-detection step the way CE's does for .NET Framework 4.8 (see Installer.iss header).
$publishDir = Join-Path $installerDir "publish\win-x64"
Reset-InstallerOutput -InstallerRoot $installerDir -RelativePath 'publish\win-x64'

# ReadyToRun is deliberately OFF. It was enabled for 0.3.0-beta (to skip ~1.6s of cold-start JIT
# on the ~30 view-models + MainWindow visual tree), and that release shipped unlaunchable on at
# least one machine: the crossgen2 images produced by the CI runner faulted during CLR assembly
# load on a different CPU, before Avalonia ever created a window - a hard native termination with
# no crash log (see the 0.3.1-beta CHANGELOG entry, and startup.log ending at "Render backend
# requested" with nothing after). An identical no-R2R build launched fine on the same machine.
# Re-enable only with a startup-sentinel fallback (relaunch with DOTNET_ReadyToRun=0 on a detected
# bootstrap crash) and testing on varied hardware, not just the build box.
Write-Output "Publishing self-contained win-x64 build to $publishDir..."
dotnet publish (Join-Path $repoRoot "src\Paperbunkr.App\Paperbunkr.App.csproj") `
    -c Release -r win-x64 --self-contained true `
    -p:PublishReadyToRun=false `
    -o $publishDir
if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed."
    exit 1
}

# File Explorer cover thumbnails (docs/superpowers/specs/2026-09-30-explorer-cover-thumbnails-design.md): the
# handler is a separate Native AOT DLL that Windows loads into its thumbnail surrogate, so it is published on
# its own and copied next to the exe (ThumbnailHandlerService looks for it there). Native AOT needs the MSVC
# linker: GitHub's windows-latest runner has it, so a failure there fails the release; on a PC without the
# "Desktop development with C++" workload the installer is still built, just without Explorer thumbnails.
$thumbnailsOut = Join-Path $installerDir "publish\shell-thumbnails"
Reset-InstallerOutput -InstallerRoot $installerDir -RelativePath 'publish\shell-thumbnails'
# The ILCompiler link step calls vswhere.exe by bare name; a normal Visual Studio install doesn't put it on PATH.
$vsInstallerDir = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer"
if ((Test-Path $vsInstallerDir) -and -not ($env:PATH -split ";" -contains $vsInstallerDir)) {
    $env:PATH = "$env:PATH;$vsInstallerDir"
}
Write-Output "Publishing Native AOT thumbnail handler..."
dotnet publish (Join-Path $repoRoot "src\Paperbunkr.ShellThumbnails\Paperbunkr.ShellThumbnails.csproj") `
    -c Release -r win-x64 -o $thumbnailsOut
if ($LASTEXITCODE -eq 0) {
    Copy-Item (Join-Path $thumbnailsOut "Paperbunkr.ShellThumbnails.dll") $publishDir -Force
} elseif ($env:GITHUB_ACTIONS -eq "true") {
    Write-Error "Native AOT publish of the thumbnail handler failed."
    exit 1
} else {
    Write-Warning "Thumbnail handler publish failed (Native AOT requires Windows and the MSVC C++ build tools) - this installer will not offer File Explorer thumbnails."
}

# Generate the combined license file (Installer.iss's LicenseFile, shown before the install-dir
# step - see docs/superpowers/specs/2026-09-09-installer-redesign-design.md decision 3). Inno's
# LicenseFile is a single accept-gate for exactly one document, but the repo has two: LICENSE
# (AGPLv3, the code license) and TERMS.md (usage/liability terms whose own opening line -
# "By downloading, installing, or running Paperbunkr... you agree to the following" - is the sort
# of claim that should be backed by a real install-time accept). Concatenate LICENSE then TERMS.md,
# stripping TERMS.md's markdown down to plain text line by line (Inno's license viewer renders no
# markdown).
$licensePath = Join-Path $repoRoot "LICENSE"
$termsPath = Join-Path $repoRoot "TERMS.md"
$combinedLicensePath = Join-Path $publishDir "..\License.txt"
$licenseLines = @()
if (Test-Path $licensePath) {
    $licenseLines += Get-Content $licensePath
}
if (Test-Path $termsPath) {
    # Get-Content (no -Raw) yields one string per line, so ^/$ anchor per line without needing
    # (?m). Order matters: strip **bold** before *italic*, and use character classes that can't
    # run past a delimiter so a stray token on a later edit can't swallow the rest of the line.
    $termsPlain = (Get-Content $termsPath) `
        -replace '^\s{0,3}#{1,6}\s+', '' `
        -replace '^\s{0,3}>\s?', '' `
        -replace '\*\*([^*]+?)\*\*', '$1' `
        -replace '__([^_]+?)__', '$1' `
        -replace '(?<![\*\w])\*([^*\r\n]+?)\*(?!\w)', '$1' `
        -replace '`([^`\r\n]+?)`', '$1' `
        -replace '\[([^\]]+?)\]\(([^)]+?)\)', '$1 ($2)' `
        -replace '^\s{0,3}[-*+]\s+', '  - '
    $licenseLines += @(
        "",
        ("=" * 80),
        "ADDITIONAL TERMS OF USE",
        ("=" * 80),
        ""
    ) + $termsPlain
}
if ($licenseLines.Count -eq 0) {
    $licenseLines = @("See LICENSE and TERMS.md in the installation folder.")
}
Set-Content -Path $combinedLicensePath -Value $licenseLines -Encoding UTF8
Write-Output "Wrote $combinedLicensePath"

# (No InfoAfter.txt / InfoBefore.txt generation any more - the installer has no "Information"
#  pages: release notes moved to the app's first-run Welcome screen, and the post-install
#  quick-start + wiki link are now the Finished page's own FinishedLabel copy and its two
#  postinstall [Run] checkboxes. See Installer.iss.)

# Compile the installer.
$setupFileParam = "PaperbunkrSetup-$Version"
Write-Output "Running Inno Setup..."
& $innoSetupPath (Join-Path $installerDir "Installer.iss") "/DMyAppVersion=$Version" "/DMyAppVersionNumeric=$VersionNumeric" "/DMyAppSetupFile=$setupFileParam"
if ($LASTEXITCODE -ne 0) {
    Write-Error "Inno Setup compilation failed."
    exit 1
}

Write-Output "Installer built: $installerDir\Output\$setupFileParam.exe"
