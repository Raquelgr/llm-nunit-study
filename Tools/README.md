# Tools

Scripts that turn the raw data of the study into the tables used in the thesis.

| Script | Reads | Writes |
|---|---|---|
| `Consolidate-AutomaticEvaluation.ps1` | `Evaluation\Automatic\<Class>\<Model>\*.txt` (build, test and coverage outputs) | `Evaluation\Automatic\consolidated.csv` |
| `aggregate.py` | `Evaluation\Manual\<Class>\test_methods.csv` and `test_files.csv` (manual evaluation) | `Evaluation\Manual\aggregated\<table>.csv` |

Both scripts find the repository root from their own location, so they can be run from any folder. Neither of them modifies its input.

## Consolidate-AutomaticEvaluation.ps1

Consolidates the raw outputs of the study (`dotnet build`, `dotnet test --collect:"XPlat Code Coverage"` and the reportgenerator text summary) into a single CSV. There is one row per set: 3 classes × 3 models × 3 sessions = 27 rows. The CSV is the only output.

### How to run

From the repository root (`C:\llm-nunit-study`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Consolidate-AutomaticEvaluation.ps1
```

`-ExecutionPolicy Bypass` applies only to that process; it does not change the machine's policy. Under PowerShell 7, use `pwsh` instead of `powershell`.

Optional parameters:

| Parameter | Default | Description |
|---|---|---|
| `-ResultsDir` | `<repo root>\Evaluation\Automatic` | Root folder of the raw data. |
| `-OutputCsv` | `<ResultsDir>\consolidated.csv` | Where to write the CSV. Allowed directly in `Evaluation\Automatic`, refused in its subfolders (see [Safety](#safety)). |

Example with a custom output path:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\Consolidate-AutomaticEvaluation.ps1 -OutputCsv C:\temp\consolidated.csv
```

Requirements: Windows PowerShell 5.1 or PowerShell 7+. No modules or extra tools are needed.

### Input

```
Evaluation\Automatic\<Class>\<Model>\<Model>_<FirstSession|SecondSession|ThirdSession>_<build|test|coverage>.txt
```

- Classes: `Retry`, `FallbackTimeout`, `CircuitBreaker`
- Models: `ChatGPT`, `Claude`, `Gemini`
- Example: `Evaluation\Automatic\Retry\Claude\Claude_SecondSession_build.txt`

The `_build` and `_test` files are UTF-16 LE, as written by `>` in Windows PowerShell 5. The `_coverage` files are ASCII. Both encodings are read correctly.

Recognized formats:

| File | Line(s) used |
|---|---|
| `_build` | `Build succeeded.` / `Build FAILED.`, `N Error(s)`, first `error CSxxxx:` |
| `_test` | `Failed: N, Passed: N, Skipped: N, Total: N` |
| `_coverage` | `Parser:`, `Classes:`, `Line coverage: N%`, `Branch coverage: N% (x of y)` |

Portuguese `dotnet` output is also recognized (`Compilação com êxito`, `Falha na compilação`, `Erro(s)`, `Com falha / Aprovado / Ignorado`), including text with accents broken by encoding. Any file that matches none of the formats is reported as an anomaly. Nothing is skipped silently.

### Output

#### `Evaluation\Automatic\consolidated.csv`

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
- **no valid submission**: there is no file at all for the set, because the model did not produce a test file. All build, test and coverage fields are `N/A`. The known, expected case is `Retry / ChatGPT / First session`.
- `0` is never used in place of `N/A`. Any value that cannot be extracted is `N/A` and is listed as an anomaly.
- `build_error_count` comes from the summary line, not from counting `error` lines, because `dotnet` prints each diagnostic twice.

#### Console

The console shows only the path of the CSV and, if there are any, the anomalies as warnings (see below). With no anomalies, it prints a single line.

### Anomaly checks

Each of these is printed as a warning. Values that cannot be extracted, or cannot be attributed to the set, are left as `N/A`. Inconsistent numbers are kept as extracted but still flagged.

- A set with no files that is not in the list of expected cases (`$ExpectedNoSubmission` in the script).
- `_build` is missing while `_test` or `_coverage` exist.
- The build compiled, but `_test` or `_coverage` is missing.
- Unrecognized format, or a summary line that is missing or repeated.
- Inconsistent numbers: `Passed + Failed + Skipped ≠ Total`, a compiled build with errors, or a failed build with `0 Error(s)`.
- A coverage summary that merges several reports (`Parser: MultiReport ...`), or that does not cover exactly one class, the class under test. In either case the coverage number cannot be attributed to the set.
- A file in `Evaluation\Automatic` whose name does not match the pattern (for example, a typo). The generated CSV is excluded from this check.

### Safety

The script never modifies, moves or deletes the raw data. The only file it writes is the CSV. If `-OutputCsv` points inside an `Evaluation\Automatic\<Class>` subfolder, the script stops before writing anything, so a wrong path cannot overwrite a raw file.

### Known limitations

- Tested on Windows PowerShell 5.1 only. The code avoids PowerShell 7-only syntax, but it was not run under PowerShell 7.
- Coverage percentages are taken as printed by reportgenerator, which rounds them. They are not recomputed from covered/coverable lines.

## aggregate.py

Aggregates the manual evaluation (RQ2 test smells, RQ3 assertiveness, RQ4 edge cases) per class and model, following the evaluation catalog in `Docs\`.

### How to run

```powershell
python .\Tools\aggregate.py
python .\Tools\aggregate.py --root <repository root> --out <folder>
```

Requirements: Python 3, standard library only.

| Option | Default | Description |
|---|---|---|
| `--root` | first folder above the script that contains `Evaluation\Manual\<Class>` for the three classes | Repository root. |
| `--out` | `<root>\Evaluation\Manual\aggregated` | Where to write the tables. |

### Input

`Evaluation\Manual\<Class>\test_methods.csv` has one row per test method and `test_files.csv` one row per test file. Within a class, a suite is identified by `(model, session)`. The `judgment` column holds the evaluator's notes, in Portuguese.

### Output

One CSV per table in `Evaluation\Manual\aggregated\`:

| Table | Content |
|---|---|
| `totals_by_model` | totals per class and model |
| `rq2_by_suite`, `rq2_ratio_by_model`, `rq2_percent_files_by_model` | RQ2 test smells |
| `rq3_by_suite`, `rq3_by_model` | RQ3 significant methods / total methods |
| `rq4_by_suite`, `rq4_by_model` | RQ4 covered edge cases / edge cases of the class |
| `oracle_by_model` | tests with an incorrect oracle |

The definitions are in the docstring at the top of the script.

### Checks

Before computing, the script checks the structure of both files and the domain of every value, and prints any problem. `superficial` must be the opposite of `significant`. No value is imputed: if a value used in a computation is outside its domain, the script prints it and stops without writing any table.

## AI assistance

These scripts and this README were written with the help of an AI assistant: **Claude Opus 5.5 (Anthropic), used through Claude Code**.

- The author defined the requirements: for `Consolidate-AutomaticEvaluation.ps1`, the input layout, CSV fields, and status and N/A rules; for `aggregate.py`, the metrics, following the evaluation catalog.
- The parsing rules of `Consolidate-AutomaticEvaluation.ps1` were derived by inspecting the actual raw files before any code was written. Its output was checked in two ways. First, three CSV rows (one compiled set, one failed build and the "no valid submission" set) were compared side by side with their source files. Second, the coverage means were recomputed independently from the raw coverage summaries.
