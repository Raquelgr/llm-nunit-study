<#
.SYNOPSIS
    Consolidates the raw study outputs (dotnet build, dotnet test, reportgenerator) into a CSV.

.DESCRIPTION
    Reads, without modifying, the files
        AutomaticEvaluation\<Class>\<Model>\<Model>_<FirstSession|SecondSession|ThirdSession>_<build|test|coverage>.txt
    and writes AutomaticEvaluation\consolidated.csv: one row per set (always 27), ';' separator, UTF-8 with BOM and
    decimal comma, so it opens directly in Excel with a Brazilian locale. Then prints to the console:
        1. anomalies (missing or unparsed files), excluding the expected "no valid submission" case;
        2. the "no valid submission" sets;
        3. compilation rate by model, by class and overall: (a) over all sets and
           (b) excluding "no valid submission" sets;
        4. mean line and branch coverage by model and by class, over compiled sets only.

    N/A rules: tests and coverage are N/A whenever the status is not "compiled"; any value that
    cannot be extracted is also N/A and is listed as an anomaly. 0 is never used in place of N/A.

    Works on Windows PowerShell 5.1 and PowerShell 7+. Keep this file ASCII-only: Windows PowerShell 5.1
    reads a .ps1 without a BOM as ANSI.

.PARAMETER ResultsDir
    Root folder of the raw data. Default: <repository root>\AutomaticEvaluation.

.PARAMETER OutputCsv
    Path of the generated CSV. Default: <ResultsDir>\consolidated.csv. It may sit directly in ResultsDir,
    but never in its <Class> subfolders, which hold the read-only raw data.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Consolidate-AutomaticEvaluation.ps1
#>
[CmdletBinding()]
param(
    [string]$ResultsDir,
    [string]$OutputCsv
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ---------------------------------------------------------------------------------------------
# Study configuration
# ---------------------------------------------------------------------------------------------
$Classes  = @('Retry', 'FallbackTimeout', 'CircuitBreaker')
$Models   = @('ChatGPT', 'Claude', 'Gemini')
$Sessions = [ordered]@{ FirstSession = 'First'; SecondSession = 'Second'; ThirdSession = 'Third' }
$Kinds    = @('build', 'test', 'coverage')

# Sets with no files at all that are known and expected (the model did not produce a test file).
# Format 'Class|Model|Session'. Any other set with no files is also "no valid submission",
# but is reported as an anomaly because it is not expected.
$ExpectedNoSubmission = @('Retry|ChatGPT|First')

$NA             = 'N/A'
$StatusCompiled = 'compiled'
$StatusFailed   = 'did not compile'
$StatusNoFile   = 'no valid submission'

$Columns = @(
    'class', 'model', 'session', 'build_status', 'build_error_count', 'first_error_code',
    'tests_total', 'tests_passed', 'tests_failed', 'tests_skipped',
    'line_coverage', 'branch_coverage', 'error_type', 'notes'
)

# Recognized formats. English: current dotnet and reportgenerator output. Portuguese: dotnet in pt-BR;
# each accented letter becomes ".{1,2}" (".{2,4}" for two in a row) so that accents broken by
# encoding (U+FFFD replacement character, or UTF-8 read as ANSI) also match. reportgenerator is not
# localized, so the coverage summary only exists in English.
# Anything that does not match these patterns becomes N/A + anomaly; nothing is silently ignored.
$Patterns = @{
    BuildOk     = 'Build succeeded\.|Compila.{2,4}o com .{1,2}xito'
    BuildFailed = 'Build FAILED\.|Falha na compila.{2,4}o'
    ErrorCount  = '(?m)^\s*(\d+) (?:Error|Erro)\(s\)\s*$'
    ErrorCode   = '\b(?:error|erro) ([A-Z]+[0-9]+)\s*:'
    TestSummary = '(?:Failed|Com falha):\s*(\d+),\s*(?:Passed|Aprovado):\s*(\d+),\s*(?:Skipped|Ignorado):\s*(\d+),\s*Total:\s*(\d+)'
    CovParser   = '(?m)^\s*Parser: (.+?)\s*$'
    CovClasses  = '(?m)^\s*Classes: (\d+)\s*$'
    CovLine     = '(?m)^\s*Line coverage: ([0-9]+(?:[.,][0-9]+)?)%'
    CovBranch   = '(?m)^\s*Branch coverage: ([0-9]+(?:[.,][0-9]+)?)%'
}

$Invariant = [System.Globalization.CultureInfo]::InvariantCulture
$PtBr      = [System.Globalization.CultureInfo]::GetCultureInfo('pt-BR')

# ---------------------------------------------------------------------------------------------
# Paths
# ---------------------------------------------------------------------------------------------
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $ResultsDir) { $ResultsDir = Join-Path $repoRoot 'AutomaticEvaluation' }

if (-not (Test-Path -LiteralPath $ResultsDir -PathType Container)) {
    throw "AutomaticEvaluation folder not found: $ResultsDir"
}
$ResultsDir = (Resolve-Path -LiteralPath $ResultsDir).ProviderPath.TrimEnd('\', '/')
if (-not $OutputCsv) { $OutputCsv = Join-Path $ResultsDir 'consolidated.csv' }
$OutputCsv = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputCsv)

$insideResults = $OutputCsv.StartsWith($ResultsDir + '\', [System.StringComparison]::OrdinalIgnoreCase)
$directlyInResults = [System.IO.Path]::GetDirectoryName($OutputCsv).Equals($ResultsDir, [System.StringComparison]::OrdinalIgnoreCase)
if ($insideResults -and -not $directlyInResults) {
    throw 'OutputCsv may sit directly in AutomaticEvaluation, but not in its subfolders: the raw data there is read-only.'
}

# ---------------------------------------------------------------------------------------------
# Reading and parsing
# ---------------------------------------------------------------------------------------------
function Read-RawOutput([string]$Path) {
    # ReadAllText honors the BOM (the _build/_test files are UTF-16 LE, written with '>' in PowerShell 5);
    # without a BOM it reads UTF-8. Line endings are normalized for the (?m)^...$ patterns.
    return ([System.IO.File]::ReadAllText($Path)) -replace "`r`n", "`n"
}

function ConvertFrom-Percent([string]$Text) {
    return [double]::Parse($Text.Replace(',', '.'), $Invariant)
}

function Read-TestSummary([string]$Path, $Row, $Issues) {
    $text  = Read-RawOutput $Path
    $found = [regex]::Matches($text, $Patterns.TestSummary)
    if ($found.Count -ne 1) {
        $Issues.Add(('_test: expected 1 summary line "Failed: N, Passed: N, Skipped: N, Total: N" (or the Portuguese equivalent), found {0}' -f $found.Count))
        return
    }
    $g       = $found[0].Groups
    $failed  = [int]$g[1].Value
    $passed  = [int]$g[2].Value
    $skipped = [int]$g[3].Value
    $total   = [int]$g[4].Value
    $Row.tests_total   = $total
    $Row.tests_passed  = $passed
    $Row.tests_failed  = $failed
    $Row.tests_skipped = $skipped
    if ($passed + $failed + $skipped -ne $total) {
        $Issues.Add(('_test: Passed + Failed + Skipped ({0}) differs from Total ({1})' -f ($passed + $failed + $skipped), $total))
    }
}

function Read-CoverageSummary([string]$Path, [string]$Class, $Row, $Issues) {
    $text = Read-RawOutput $Path

    # Only accept values that belong to the set: a single report ("Parser: Cobertura") covering a
    # single class, the class under test. "MultiReport" mixes in previous runs.
    $parser  = [regex]::Match($text, $Patterns.CovParser)
    $classes = [regex]::Match($text, $Patterns.CovClasses)
    $target  = 'LlmNUnitStudy.Api.Services.{0}.{0}Service' -f $Class
    if (-not $parser.Success -or -not $classes.Success) {
        $Issues.Add('_coverage: unrecognized format ("Parser:" / "Classes:" lines of the reportgenerator summary not found)')
        return
    }
    if ($parser.Groups[1].Value -ne 'Cobertura') {
        $Issues.Add(('_coverage: summary merges more than one report (Parser: {0}); coverage set to N/A' -f $parser.Groups[1].Value))
        return
    }
    if ($classes.Groups[1].Value -ne '1' -or -not $text.Contains($target)) {
        $Issues.Add(('_coverage: expected exactly 1 class ({0}), found "Classes: {1}"; coverage set to N/A' -f $target, $classes.Groups[1].Value))
        return
    }

    $line = [regex]::Match($text, $Patterns.CovLine)
    if ($line.Success) { $Row.line_coverage = ConvertFrom-Percent $line.Groups[1].Value }
    else { $Issues.Add('_coverage: "Line coverage: N%" line not found') }

    $branch = [regex]::Match($text, $Patterns.CovBranch)
    if ($branch.Success) { $Row.branch_coverage = ConvertFrom-Percent $branch.Groups[1].Value }
    else { $Issues.Add('_coverage: "Branch coverage: N%" line not found') }
}

$anomalies    = New-Object 'System.Collections.Generic.List[string]'
$noSubmission = New-Object 'System.Collections.Generic.List[string]'
$rows         = New-Object 'System.Collections.Generic.List[object]'
$knownPaths   = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)

foreach ($class in $Classes) {
    foreach ($model in $Models) {
        foreach ($sessionName in $Sessions.Keys) {
            $session = $Sessions[$sessionName]
            $label   = '{0} / {1} / {2} session' -f $class, $model, $session
            $issues  = New-Object 'System.Collections.Generic.List[string]'

            $files = @{}
            foreach ($kind in $Kinds) {
                $path = [System.IO.Path]::Combine($ResultsDir, $class, $model, ('{0}_{1}_{2}.txt' -f $model, $sessionName, $kind))
                [void]$knownPaths.Add($path)
                if (Test-Path -LiteralPath $path -PathType Leaf) { $files[$kind] = $path }
            }

            $row = [ordered]@{}
            foreach ($column in $Columns) { $row[$column] = $NA }
            $row.class      = $class
            $row.model      = $model
            $row.session    = $session
            $row.error_type = ''
            $row.notes      = ''

            if ($files.Count -eq 0) {
                $row.build_status = $StatusNoFile
                if ($ExpectedNoSubmission -contains ('{0}|{1}|{2}' -f $class, $model, $session)) {
                    $noSubmission.Add(('{0}: {1} - no files in AutomaticEvaluation; the model did not produce a test file (expected)' -f $label, $StatusNoFile))
                }
                else {
                    $noSubmission.Add(('{0}: {1} - no files in AutomaticEvaluation (NOT expected, see anomalies)' -f $label, $StatusNoFile))
                    $issues.Add('no files found; marked as "no valid submission", but this set is not in the list of expected cases')
                }
            }
            elseif (-not $files.ContainsKey('build')) {
                $present = ($files.Keys | Sort-Object | ForEach-Object { "_$_" }) -join ', '
                $issues.Add(('_build missing, but {0} exist(s); status, tests and coverage set to N/A' -f $present))
            }
            else {
                $text   = Read-RawOutput $files['build']
                $ok     = [regex]::IsMatch($text, $Patterns.BuildOk)
                $failed = [regex]::IsMatch($text, $Patterns.BuildFailed)
                if ($ok -and -not $failed)     { $row.build_status = $StatusCompiled }
                elseif ($failed -and -not $ok) { $row.build_status = $StatusFailed }
                else { $issues.Add('_build: unrecognized format (expected "Build succeeded." / "Build FAILED." or the Portuguese equivalent)') }

                # dotnet repeats the diagnostics at the end of the output; the reliable count is the "N Error(s)" summary.
                $counts = [regex]::Matches($text, $Patterns.ErrorCount)
                if ($counts.Count -eq 1) { $row.build_error_count = [int]$counts[0].Groups[1].Value }
                else { $issues.Add(('_build: expected 1 "N Error(s)" line, found {0}' -f $counts.Count)) }
                $errorCount = $row.build_error_count

                if ($row.build_status -eq $StatusFailed) {
                    $code = [regex]::Match($text, $Patterns.ErrorCode)
                    if ($code.Success) { $row.first_error_code = $code.Groups[1].Value }
                    else { $issues.Add('_build: build failed, but no error code (e.g. "error CS1061:") was found') }
                    if ($errorCount -is [int] -and $errorCount -eq 0) { $issues.Add('_build: build failed, but the summary says "0 Error(s)"') }

                    $extra = @(@('test', 'coverage') | Where-Object { $files.ContainsKey($_) } | ForEach-Object { "_$_" })
                    if ($extra.Count -gt 0) {
                        $issues.Add(('build failed, but {0} exist(s); ignored, tests and coverage set to N/A' -f ($extra -join ', ')))
                    }
                }
                elseif ($row.build_status -eq $StatusCompiled) {
                    if ($errorCount -is [int] -and $errorCount -ne 0) {
                        $issues.Add(('_build: build compiled, but the summary says "{0} Error(s)"' -f $errorCount))
                    }

                    if ($files.ContainsKey('test')) { Read-TestSummary $files['test'] $row $issues }
                    else { $issues.Add('_test missing although the build compiled') }

                    if ($files.ContainsKey('coverage')) { Read-CoverageSummary $files['coverage'] $class $row $issues }
                    else { $issues.Add('_coverage missing although the build compiled') }
                }
            }

            foreach ($issue in $issues) { $anomalies.Add(('{0}: {1}' -f $label, $issue)) }
            $rows.Add([pscustomobject]$row)
        }
    }
}

# Files whose names do not match the pattern (e.g. a typo) are not read; without this warning they
# would only show up as "missing" in the right set. The CSV written by this script is not one of them.
$unexpected = @(Get-ChildItem -LiteralPath $ResultsDir -Recurse -File |
    Where-Object { -not $knownPaths.Contains($_.FullName) -and $_.FullName -ne $OutputCsv })
foreach ($file in $unexpected) {
    $anomalies.Add(('file in AutomaticEvaluation does not match the naming pattern (not read): {0}' -f $file.FullName.Substring($ResultsDir.Length + 1)))
}

# ---------------------------------------------------------------------------------------------
# CSV
# ---------------------------------------------------------------------------------------------
function ConvertTo-CsvField($Value) {
    # Decimal comma: the CSV is meant to be opened in Excel with a Brazilian locale.
    if ($Value -is [double]) { $text = $Value.ToString('0.##', $PtBr) } else { $text = [string]$Value }
    if ($text -match '[;"\n]') { return '"' + $text.Replace('"', '""') + '"' }
    return $text
}

$csvLines = New-Object 'System.Collections.Generic.List[string]'
$csvLines.Add($Columns -join ';')
foreach ($r in $rows) {
    $fields = foreach ($column in $Columns) { ConvertTo-CsvField $r.$column }
    $csvLines.Add($fields -join ';')
}
[System.IO.File]::WriteAllLines($OutputCsv, $csvLines.ToArray(), (New-Object System.Text.UTF8Encoding $true))

# ---------------------------------------------------------------------------------------------
# Console report
# ---------------------------------------------------------------------------------------------
function Write-Section([string]$Title) {
    Write-Host ''
    $line = ('== {0} ' -f $Title).PadRight(96, '=')
    Write-Host $line
}

function Format-Percent([int]$Part, [int]$Whole) {
    if ($Whole -eq 0) { return $NA }
    return (100.0 * $Part / $Whole).ToString('0.0', $Invariant) + '%'
}

function Format-Mean([object[]]$Values) {
    if ($Values.Count -eq 0) { return $NA }
    return ($Values | Measure-Object -Average).Average.ToString('0.00', $Invariant) + '%'
}

function Write-RateLine([string]$Label, [object[]]$Set) {
    $all       = $Set.Count
    $compiled  = @($Set | Where-Object { $_.build_status -eq $StatusCompiled }).Count
    $submitted = @($Set | Where-Object { $_.build_status -ne $StatusNoFile }).Count
    Write-Host ('    {0,-16}(a) {1,2}/{2,-2} = {3,6}     (b) {1,2}/{4,-2} = {5,6}' -f $Label, $compiled, $all, (Format-Percent $compiled $all), $submitted, (Format-Percent $compiled $submitted))
}

function Write-RateBlock([string]$Title, [string]$Property, [string[]]$Keys) {
    Write-Host "  $Title"
    foreach ($key in $Keys) { Write-RateLine $key @($rows | Where-Object { $_.$Property -eq $key }) }
}

function Write-CoverageBlock([string]$Title, [string]$Property, [string[]]$Keys) {
    Write-Host "  $Title"
    foreach ($key in $Keys) {
        $compiled = @($rows | Where-Object { $_.$Property -eq $key -and $_.build_status -eq $StatusCompiled })
        $line     = @($compiled | Where-Object { $_.line_coverage -is [double] } | ForEach-Object { $_.line_coverage })
        $branch   = @($compiled | Where-Object { $_.branch_coverage -is [double] } | ForEach-Object { $_.branch_coverage })
        Write-Host ('    {0,-16}line: {1,8} (n={2})     branch: {3,8} (n={4})     [compiled: {5}]' -f $key, (Format-Mean $line), $line.Count, (Format-Mean $branch), $branch.Count, $compiled.Count)
    }
}

Write-Host ('CSV written: {0} ({1} data rows + header)' -f $OutputCsv, $rows.Count)

Write-Section '1) Anomalies (missing or unparsed files)'
if ($anomalies.Count -eq 0) { Write-Host '  No anomalies.' }
else { foreach ($anomaly in $anomalies) { Write-Host "  - $anomaly" } }

Write-Section ('2) Sets with "{0}"' -f $StatusNoFile)
if ($noSubmission.Count -eq 0) { Write-Host '  None.' }
else { foreach ($entry in $noSubmission) { Write-Host "  - $entry" } }

Write-Section '3) Compilation rate'
Write-Host ('  (a) compiled / all sets ("{0}" counts as a failure)' -f $StatusNoFile)
Write-Host ('  (b) compiled / submitted sets ("{0}" excluded)' -f $StatusNoFile)
Write-RateBlock 'By model' 'model' $Models
Write-RateBlock 'By class' 'class' $Classes
Write-Host '  Overall'
# ToArray() instead of @($rows): in Windows PowerShell 5.1, @() over a List[object] throws "Argument types do not match".
Write-RateLine 'All' $rows.ToArray()

Write-Section '4) Mean coverage (compiled sets only)'
Write-Host '  n = number of sets included in the mean'
Write-CoverageBlock 'By model' 'model' $Models
Write-CoverageBlock 'By class' 'class' $Classes
