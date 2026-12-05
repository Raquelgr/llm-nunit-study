# Consolidate-AutomaticEvaluation.ps1

Consolidates the raw outputs of the study (`dotnet build`, `dotnet test --collect:"XPlat Code Coverage"` and the reportgenerator text summary) into a single CSV. There is one row per set: 3 classes × 3 models × 3 sessions = 27 rows. It also prints a short report to the console.

## How to run

From the repository root (`C:\llm-nunit-study`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Consolidate-AutomaticEvaluation.ps1
```

`-ExecutionPolicy Bypass` applies only to that process; it does not change the machine's policy. Under PowerShell 7, use `pwsh` instead of `powershell`.

Optional parameters:

| Parameter | Default | Description |
|---|---|---|
| `-ResultsDir` | `<repo root>\AutomaticEvaluation` | Root folder of the raw data. |
| `-OutputCsv` | `<ResultsDir>\consolidated.csv` | Where to write the CSV. Allowed directly in `AutomaticEvaluation`, refused in its subfolders (see [Safety](#safety)). |

Example with a custom output path:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Consolidate-AutomaticEvaluation.ps1 -OutputCsv C:\temp\consolidated.csv
```

Requirements: Windows PowerShell 5.1 or PowerShell 7+. No modules or extra tools are needed.

## Input

```
AutomaticEvaluation\<Class>\<Model>\<Model>_<FirstSession|SecondSession|ThirdSession>_<build|test|coverage>.txt
```

- Classes: `Retry`, `FallbackTimeout`, `CircuitBreaker`
- Models: `ChatGPT`, `Claude`, `Gemini`
- Example: `AutomaticEvaluation\Retry\Claude\Claude_SecondSession_build.txt`

The `_build` and `_test` files are UTF-16 LE, as written by `>` in Windows PowerShell 5. The `_coverage` files are ASCII. Both encodings are read correctly.

Recognized formats:

| File | Line(s) used |
|---|---|
| `_build` | `Build succeeded.` / `Build FAILED.`, `N Error(s)`, first `error CSxxxx:` |
| `_test` | `Failed: N, Passed: N, Skipped: N, Total: N` |
| `_coverage` | `Parser:`, `Classes:`, `Line coverage: N%`, `Branch coverage: N% (x of y)` |

Portuguese `dotnet` output is also recognized (`Compilação com êxito`, `Falha na compilação`, `Erro(s)`, `Com falha / Aprovado / Ignorado`), including text with accents broken by encoding. Any file that matches none of the formats is reported as an anomaly. Nothing is skipped silently.

## Output

### `AutomaticEvaluation\consolidated.csv`

The file uses a `;` separator, UTF-8 with BOM, and a decimal comma (`87,5`), so it opens directly in Excel with a Brazilian locale.

| Column | Content | Source |
|---|---|---|
| `class`, `model`, `session` | e.g. `Retry`, `Claude`, `Second` (`First`, `Second` or `Third`) | folder and file name |
| `build_status` | `compiled`, `did not compile` or `no valid submission` | `_build` |
| `build_error_count` | number from the `N Error(s)` summary line | `_build` |
| `first_error_code` | e.g. `CS1061`; `N/A` when the build compiled | `_build` |
| `tests_total`, `tests_passed`, `tests_failed`, `tests_skipped` | test counts | `_test` |
| `line_coverage`, `branch_coverage` | percentage, 0–100 | `_coverage` |
| `error_type`, `notes` | always empty; filled in manually | — |

Status and N/A rules:

- **compiled**: the `_build` file shows a successful build.
- **did not compile**: the `_build` file shows a failed build. The `_test` and `_coverage` files are not expected to exist, so tests and coverage are `N/A`.
- **no valid submission**: there is no file at all for the set, because the model did not produce a test file. All build, test and coverage fields are `N/A`. The known, expected case is `Retry / ChatGPT / session 1`.
- `0` is never used in place of `N/A`. Any value that cannot be extracted is `N/A` and is listed as an anomaly.
- `build_error_count` comes from the summary line, not from counting `error` lines, because `dotnet` prints each diagnostic twice.

### Console report

1. **Anomalies**: missing or unparsed files. The expected "no valid submission" case is not listed here.
2. **Sets with "no valid submission"**.
3. **Compilation rate** by model, by class and overall:
   - (a) `compiled / all sets`, where "no valid submission" counts as a failure.
   - (b) `compiled / submitted sets`, where "no valid submission" is excluded.
4. **Mean line and branch coverage** by model and by class, over compiled sets only. Each mean shows how many sets were included (`n`).

## Anomaly checks

Each of these adds a line to the anomaly report. Values that cannot be extracted, or cannot be attributed to the set, are left as `N/A`. Inconsistent numbers are kept as extracted but still flagged.

- A set with no files that is not in the list of expected cases (`$ExpectedNoSubmission` in the script).
- `_build` is missing while `_test` or `_coverage` exist.
- The build compiled, but `_test` or `_coverage` is missing.
- Unrecognized format, or a summary line that is missing or repeated.
- Inconsistent numbers: `Passed + Failed + Skipped ≠ Total`, a compiled build with errors, or a failed build with `0 Error(s)`.
- A coverage summary that merges several reports (`Parser: MultiReport ...`), or that does not cover exactly one class, the class under test. In either case the coverage number cannot be attributed to the set.
- A file in `AutomaticEvaluation` whose name does not match the pattern (for example, a typo). The generated CSV is excluded from this check.

## Safety

The script never modifies, moves or deletes the raw data. The only file it writes is the CSV. If `-OutputCsv` points inside a `AutomaticEvaluation\<Class>` subfolder, the script stops before writing anything, so a wrong path cannot overwrite a raw file.

## Known limitations

- Tested on Windows PowerShell 5.1 only. The code avoids PowerShell 7-only syntax, but it was not run under PowerShell 7.
- Coverage percentages are taken as printed by reportgenerator, which rounds them. They are not recomputed from covered/coverable lines.

## AI assistance

This script and this README were written with the help of an AI assistant: **Claude Opus 5.5 (Anthropic), used through Claude Code**.

- The author defined the requirements: input layout, CSV fields, status and N/A rules, and the contents of the report.
- The parsing rules were derived by inspecting the actual raw files before any code was written.
- The output was checked in two ways. First, three CSV rows (one compiled set, one failed build and the "no valid submission" set) were compared side by side with their source files. Second, the coverage means were recomputed independently from the raw coverage summaries.
