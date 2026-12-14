param(
    [Parameter(Mandatory)][ValidateSet('doctor', 'headless', 'launch', 'cleanup')][string]$Mode,
    [string]$Filter,
    [string]$Probe,
    [string]$Run,
    [string]$Evidence
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
$runsRoot = Join-Path $env:TEMP 'paperbunkr-verify'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$appBin = Join-Path $repo 'src\Paperbunkr.App\bin\Debug'

function Get-BuildProcess {
    Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='testhost.exe'" |
        Where-Object { $_.CommandLine -match '(\sbuild\s|\stest\s|\srun\s|testhost)' -and $_.CommandLine -notmatch 'nodemode' }
}

function Get-AppExe {
    if (-not (Test-Path $appBin)) { return $null }
    Get-ChildItem $appBin -Recurse -Filter 'Paperbunkr.App.exe' | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
}

function Assert-NoBuild {
    $busy = @(Get-BuildProcess)
    if ($busy.Count -gt 0) {
        $busy | ForEach-Object { Write-Output "busy: $($_.ProcessId) $($_.CommandLine)" }
        throw 'Another build or test is running. Wait for it; do not stop it.'
    }
}

switch ($Mode) {
    'doctor' {
        Write-Output "repo: $repo"
        Write-Output "sdk: $(dotnet --version)"
        $exe = Get-AppExe
        if ($null -eq $exe) {
            Write-Output 'app build: none (dotnet build src/Paperbunkr.App/Paperbunkr.App.csproj)'
        }
        else {
            $newest = Get-ChildItem (Join-Path $repo 'src\Paperbunkr.App'), (Join-Path $repo 'src\Paperbunkr.Data') -Recurse -Include *.cs, *.axaml |
                Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
                Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
            $dll = Join-Path $exe.DirectoryName 'Paperbunkr.App.dll'
            $built = (Get-Item $dll).LastWriteTimeUtc
            Write-Output "app build: $($exe.FullName)"
            Write-Output "built: $built  newest source: $($newest.LastWriteTimeUtc) ($($newest.Name))"
            if ($newest.LastWriteTimeUtc -gt $built) { Write-Output 'STALE: rebuild before using launch mode.' }
        }
        $apps = @(Get-Process Paperbunkr.App, Paperbunkr -ErrorAction SilentlyContinue)
        Write-Output "running app instances: $($apps.Count)"
        $apps | ForEach-Object { Write-Output "  $($_.Id) $($_.Path)" }
        $busy = @(Get-BuildProcess)
        Write-Output "other builds/tests: $($busy.Count)"
        $busy | ForEach-Object { Write-Output "  $($_.ProcessId) $($_.CommandLine)" }
    }
    'headless' {
        if (-not $Filter -and -not $Probe) { throw 'Pass -Filter <class> or -Probe <file>.' }
        Assert-NoBuild
        if (-not $Evidence) { $Evidence = Join-Path $repo "TestResults\verify\$stamp" }
        New-Item -ItemType Directory -Force $Evidence | Out-Null
        $copied = $null
        try {
            if ($Probe) {
                $name = "ZzVerifyProbe_$($stamp.Replace('-', '_'))_$PID"
                $copied = Join-Path $repo "src\Paperbunkr.App.Tests\$name.cs"
                (Get-Content $Probe -Raw) -replace '\bZzVerifyProbe\b', $name | Set-Content $copied -Encoding utf8
                if (-not $Filter) { $Filter = "FullyQualifiedName~$name" }
            }
            elseif ($Filter -notmatch '[~=]') {
                $Filter = "FullyQualifiedName~$Filter"
            }
            $env:PB_RENDER_OUT = $Evidence
            dotnet test (Join-Path $repo 'src\Paperbunkr.App.Tests\Paperbunkr.App.Tests.csproj') --filter $Filter --blame-hang-timeout 3m |
                Tee-Object (Join-Path $Evidence 'test-output.txt')
            $code = $LASTEXITCODE
        }
        finally {
            if ($copied -and (Test-Path $copied)) { Remove-Item $copied -Confirm:$false }
            Remove-Item Env:PB_RENDER_OUT -ErrorAction SilentlyContinue
        }
        dotnet build-server shutdown | Out-Null
        Write-Output "evidence: $Evidence"
        Get-ChildItem $Evidence | ForEach-Object { Write-Output "  $($_.Name)" }
        exit $code
    }
    'launch' {
        $exe = Get-AppExe
        if ($null -eq $exe) { throw 'No app build. Build src/Paperbunkr.App first.' }
        if (-not $Run) {
            Assert-NoBuild
            $Run = Join-Path $runsRoot $stamp
            New-Item -ItemType Directory -Force $Run | Out-Null
            dotnet run (Join-Path $PSScriptRoot 'seed.cs') -- $Run
            if ($LASTEXITCODE -ne 0) { throw 'Seeding failed.' }
        }
        $db = Join-Path $Run 'data\paperbunkr.db'
        if (-not (Test-Path $db)) { throw "No seeded database at $db" }
        $env:PAPERBUNKR_DATA_DIR = Join-Path $Run 'data'
        $env:PAPERBUNKR_DB_PATH = $db
        try {
            $process = Start-Process $exe.FullName -PassThru
        }
        finally {
            Remove-Item Env:PAPERBUNKR_DATA_DIR, Env:PAPERBUNKR_DB_PATH -ErrorAction SilentlyContinue
        }
        Set-Content (Join-Path $Run 'pid.txt') $process.Id -Encoding ascii
        Write-Output "run: $Run"
        Write-Output "pid: $($process.Id)"
        Write-Output "log: $(Join-Path $Run 'data\logs\startup.log')"
    }
    'cleanup' {
        if (-not $Run) { throw 'Pass -Run <run folder>.' }
        $full = (Resolve-Path $Run).Path
        $allowed = (Resolve-Path $runsRoot).Path + '\'
        if (-not $full.StartsWith($allowed, [StringComparison]::OrdinalIgnoreCase)) { throw "Only folders under $allowed can be removed." }
        $pidFile = Join-Path $full 'pid.txt'
        if (Test-Path $pidFile) {
            $running = Get-Process -Id ([int](Get-Content $pidFile)) -ErrorAction SilentlyContinue
            if ($running -and $running.ProcessName -like 'Paperbunkr*') {
                throw "The isolated app (pid $($running.Id)) is still open. Ask for it to be closed; never force-kill it."
            }
        }
        Remove-Item $full -Recurse -Force -Confirm:$false
        Write-Output "removed: $full"
    }
}
