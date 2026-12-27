# Builds, tests and packs the version that src\Common.props names, into deploy\<version> and deploy\PlanResearch-<version>.zip.
#   tools\package.ps1 -EsapiDir "<folder with the Eclipse scripting files>"
#   -Replace     packs a version again that has not been handed out yet
param([string]$EsapiDir = "C:\Program Files (x86)\Varian\RTM\16.1\esapi\API", [switch]$Replace)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$version = "" + (([xml](Get-Content (Join-Path $root "src\Common.props"))).Project.PropertyGroup.Version)
if ((Get-Content (Join-Path $root "src\Core\Model.cs") -Raw) -notmatch "Version = `"$([Regex]::Escape($version))`"") { throw "src\Common.props says version $version, but ToolInfo.Version in src\Core\Model.cs says something else." }
if (-not (Test-Path (Join-Path $EsapiDir "VMS.TPS.Common.Model.API.dll"))) { throw "The Eclipse scripting files are not in $EsapiDir. Give their folder with -EsapiDir." }
$deploy = Join-Path $root "deploy"
$to = Join-Path $deploy $version
$zip = Join-Path $deploy "PlanResearch-$version.zip"
if ((Test-Path $to) -and -not $Replace) { throw "deploy\$version exists already. Raise the version, or use -Replace when nobody has it yet." }

if (-not (Test-Path (Join-Path $root "tests\ReaderTests"))) { throw "A package is only made after the proof that the programs only read. Its tests are not part of the public repository." }
& (Join-Path $PSScriptRoot "test.ps1") -EsapiDir $EsapiDir
if ($LASTEXITCODE -ne 0) { throw "Not packed, because a test failed." }

if (Test-Path $to) { Remove-Item -Recurse -Force $to }
if (Test-Path $zip) { Remove-Item -Force $zip }
$eclipse = Join-Path $to "1 On the PC with Eclipse"
$desk = Join-Path $to "2 At your desk"
New-Item -ItemType Directory -Force $eclipse, $desk | Out-Null
Copy-Item (Join-Path $root "src\Collector\bin\Release\PlanResearch.Collector.exe"), (Join-Path $root "src\Plugin\bin\Release\PlanResearch.esapi.dll") $eclipse
Copy-Item (Join-Path $root "src\Study\bin\Release\PlanResearch.Study.exe") $desk
Copy-Item (Join-Path $root "package\START HERE.txt") $to
Copy-Item (Join-Path $root "LICENSE") (Join-Path $to "LICENSE.txt")
Copy-Item (Join-Path $root "docs\VALIDATION.md") $to

$files = Get-ChildItem -Recurse -File $to
$foreign = $files | Where-Object { $_.Name -like "VMS.*" -or $_.VersionInfo.CompanyName -match "Varian" }
if ($foreign) { Remove-Item -Recurse -Force $to; throw "Files of Varian got into the package: $($foreign.Name -join ', ')" }

# The proof once more, on exactly the files that are handed out.
$env:RESEARCH_PROGRAMS = (Join-Path $eclipse "PlanResearch.esapi.dll") + ";" + (Join-Path $eclipse "PlanResearch.Collector.exe") + ";" + (Join-Path $desk "PlanResearch.Study.exe")
try {
    $proof = & dotnet test (Join-Path $root "tests\ReaderTests") -c Release --no-build --nologo --filter "FullyQualifiedName~.ReadOnlyTests."
    if ($LASTEXITCODE -ne 0) { $proof | Write-Host; throw "The proof failed for the packed files." }
} finally { $env:RESEARCH_PROGRAMS = "" }

$l = @("Plan Research $version", "Built $(Get-Date -Format 'yyyy-MM-dd HH:mm') for Eclipse 16.1 (.NET Framework 4.6.1, 64 bit)", "Every test passed. The two programs for Eclipse were scanned: they only read.", "All three programs were scanned: they have no code for the internet or for e-mail.", "", "SHA-256 of the files:")
foreach ($f in $files | Sort-Object FullName) { $l += (Get-FileHash $f.FullName).Hash + "  " + $f.FullName.Substring($to.Length + 1) }
[IO.File]::WriteAllLines((Join-Path $to "BUILD.txt"), $l)
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, "Create")
try { foreach ($f in Get-ChildItem -Recurse -File $to) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $f.FullName, $f.FullName.Substring($to.Length + 1).Replace("\", "/"), "Optimal") } }
finally { $archive.Dispose() }
Write-Host "Packed: $zip"
Write-Host ("SHA-256: " + (Get-FileHash $zip).Hash)
