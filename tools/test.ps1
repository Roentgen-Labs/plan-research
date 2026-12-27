# Builds everything and runs every test, in parts that run side by side.
#   tools\test.ps1                          without Eclipse files: everything except the two programs for Eclipse
#   tools\test.ps1 -EsapiDir "<folder>"     also builds the Collector and the script, and proves that they only read
param([string]$EsapiDir = "C:\Program Files (x86)\Varian\RTM\16.1\esapi\API", [int]$AtOnce = [Math]::Max(1, [Math]::Min(6, [Environment]::ProcessorCount - 1)))

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$logs = Join-Path ([IO.Path]::GetTempPath()) ("plan-research-tests-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Force $logs | Out-Null

function Build([string]$project, [string[]]$more) {
    & dotnet build (Join-Path $root $project) -c Release -v q --nologo @more | Where-Object { $_ -match ": (error|warning) " } | Select-Object -Unique
    if ($LASTEXITCODE -ne 0) { throw "$project could not be built." }
}
$watch = [Diagnostics.Stopwatch]::StartNew()
if (Test-Path (Join-Path $EsapiDir "VMS.TPS.Common.Model.API.dll")) {
    Build "src\Plugin" @("-p:EsapiDir=$EsapiDir")
    Build "src\Collector" @("-p:EsapiDir=$EsapiDir")
} else {
    # Old programs would be tested instead of the present source, so they must not lie around.
    foreach ($old in "src\Plugin\bin\Release\PlanResearch.esapi.dll", "src\Collector\bin\Release\PlanResearch.Collector.exe") { if (Test-Path (Join-Path $root $old)) { Remove-Item (Join-Path $root $old) } }
    Write-Host "No Eclipse files in $EsapiDir, so the two programs for Eclipse are not built."
}
# The stand-in for the Eclipse scripting interface is not part of the public repository.
$standIn = Test-Path (Join-Path $root "tests\FakeEsapi")
if (-not $standIn) { Write-Host "Without the stand-in for Eclipse, the reader and the windows are not tested." }
foreach ($p in @("src\Study", "tests\CoreTests", "tests\Probe") + $(if ($standIn) { "tests\ReaderTests", "tests\UiCheck" })) { Build $p @() }
Write-Host ("Built in {0:F0} s" -f $watch.Elapsed.TotalSeconds)

# The finished programs are really started. A test of the windows alone does not see a fault in the start.
function Starts([string]$program, [string]$arguments, [string]$title) {
    $file = Join-Path $root $program
    if (-not (Test-Path $file)) { return }
    $q = if ($arguments) { Start-Process $file $arguments -PassThru } else { Start-Process $file -PassThru }
    $null = $q.Handle
    for ($i = 0; $i -lt 60 -and -not $q.HasExited -and -not $q.MainWindowTitle; $i++) { Start-Sleep -Milliseconds 250; $q.Refresh() }
    $seen = if ($q.HasExited) { "ended with code $($q.ExitCode)" } else { $q.MainWindowTitle }
    if (-not $q.HasExited) { Stop-Process -Id $q.Id }
    if ($seen -ne $title) { throw "$program $arguments does not start: $seen" }
    Write-Host "ok      start of $program $arguments"
}
Starts "src\Study\bin\Release\PlanResearch.Study.exe" "--demo" "Plan Research"
Starts "src\Collector\bin\Release\PlanResearch.Collector.exe" "" "Plan Research, Collector"
Starts "src\Collector\bin\Release\PlanResearch.Collector.exe" "`"$EsapiDir`"" "Plan Research, Collector"

$parts = New-Object Collections.Queue
function Part([string]$name, [string]$program, [string]$arguments) { $parts.Enqueue([pscustomobject]@{ Name = $name; Program = $program; Arguments = $arguments }) }
$ui = Join-Path $root "tests\UiCheck\bin\Release\UiCheck.exe"
$probe = Join-Path $root "tests\Probe\bin\Release\net9.0\Probe.dll"
if ($standIn) { Part "reader and proof of reading only" "dotnet" "test `"$root\tests\ReaderTests`" -c Release --no-build --nologo" }
Part "core" "dotnet" "test `"$root\tests\CoreTests`" -c Release --no-build --nologo"
if ($standIn) { foreach ($w in "study", "walk", "eclipse") { Part "windows, $w" $ui "`"$logs\$w`" $w" } }
# Two halves with their own random numbers.
Part "made-up studies, seed 100000" "dotnet" "`"$probe`" simulate 5000 100000"
Part "made-up studies, seed 200000" "dotnet" "`"$probe`" simulate 5000 200000"
& python -c "import scipy" 2>$null
if ($LASTEXITCODE -eq 0) { Part "statistics against SciPy" "python" "`"$root\tools\check_statistics.py`"" } else { Write-Host "Python with SciPy is not here, so the statistics are not compared with it." }

$watch.Restart()
$running = @(); $failed = 0; $n = 0
while ($parts.Count -gt 0 -or $running.Count -gt 0) {
    while ($parts.Count -gt 0 -and $running.Count -lt $AtOnce) {
        $p = $parts.Dequeue(); $n++
        $log = Join-Path $logs "$n.log"
        $q = Start-Process $p.Program $p.Arguments -WorkingDirectory $root -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
        $null = $q.Handle            # without this, Windows PowerShell forgets the exit code
        $running += [pscustomobject]@{ Part = $p; Process = $q; Log = $log }
    }
    Start-Sleep -Milliseconds 200
    foreach ($r in @($running | Where-Object { $_.Process.HasExited })) {
        $ok = $r.Process.ExitCode -eq 0
        $text = @(Get-Content $r.Log) + @(Get-Content "$($r.Log).err")
        $sum = @($text | Where-Object { $_ -match "^(Passed!|Failed!)|%|agree|largest" } | ForEach-Object { $_ -replace "\s+", " " }) -join "`n          "
        if ($r.Part.Name -like "windows*") { $sum = "" + @($text | Where-Object { $_ -match "^  ok" }).Count + " points" }
        Write-Host ("{0}  {1}: {2}" -f $(if ($ok) { "ok    " } else { "FAILED" }), $r.Part.Name, $sum)
        if (-not $ok) { $failed++; $text | Select-Object -Last 60 | ForEach-Object { Write-Host "        $_" } }
        $running = @($running | Where-Object { $_ -ne $r })
    }
}
Remove-Item -Recurse -Force $logs
Write-Host ("Tested in {0:F0} s" -f $watch.Elapsed.TotalSeconds)
if ($failed -gt 0) { Write-Host "$failed parts failed."; exit 1 }
Write-Host $(if ($standIn) { "Everything passed." } else { "Everything that can be tested without the stand-in passed." })
exit 0
