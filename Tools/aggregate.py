#!/usr/bin/env python3
# Written with the assistance of Claude Code (model: Claude Opus 5.5, Anthropic).
"""Aggregate the manual-analysis results (RQ2, RQ3, RQ4) per class and model.

Usage:
    python aggregate.py
    python aggregate.py --root <folder> --out <folder>

Inputs : <root>/Evaluation/Manual/<Class>/test_methods.csv and test_files.csv
Outputs: <root>/Evaluation/Manual/aggregated/<table>.csv   (override with --out)

<root> is the repository root: the first folder, starting at this script's folder and going up,
whose Evaluation/Manual folder contains the three class folders. Override with --root.

Input tables:
  * Within a class, a suite is identified by (model, session).
  * superficial and significant are complementary (catalog in Docs/, Section 2.3): "a test is significant if it has at 
  least one significant assertion for the scenario it sets up; otherwise, it is superficial." Only significant 
  enters the tables; superficial is checked for its domain and for being the opposite.

Definitions follow the manual evaluation catalog (Docs/):
  * RQ2 (Section 1.1):
      - method smells (Assertion Roulette, Eager, Magic Number, Sleepy): per file, methods with the smell / methods of 
      the file;
      - file smells (General Fixture, Lazy): present/absent per file;
      - for all smells, % of files with at least one occurrence.
      - "No double counting": a method without assertions (assert_count == 0) does not enter RQ2 
      (excluded from numerator and denominator; the excluded count is reported).
      - Sleepy Test does not apply to Retry (left empty).
  * RQ3: significant methods / total methods, per suite.
  * RQ4: covered edge-case lines / total lines of the class, per suite, total and per category. 
  Appendix A lines are not part of the lists below.

No value is imputed. If a value used in a computation is outside its domain, the script prints it and stops 
without writing tables.
"""

import argparse
import csv
import sys
from collections import OrderedDict, defaultdict
from pathlib import Path

INPUT_SUBPATH = ("Evaluation", "Manual")
OUT_SUBPATH = ("Evaluation", "Manual", "aggregated")
METHODS_FILE = "test_methods.csv"
FILES_FILE = "test_files.csv"
CLASSES = ["Retry", "FallbackTimeout", "CircuitBreaker"]
CLASS_COLUMN_VALUE = {
    "Retry": "RetryService",
    "FallbackTimeout": "FallbackTimeoutService",
    "CircuitBreaker": "CircuitBreakerService",
}

# Catalog Tables 3-5. Code = category letter + order of the row within its category in the table 
# (V = Validacao, N = Nucleo, F = Fronteira, T = Estado e tempo).
EDGE_LINES = {
    "Retry": ["V1", "V2", "N1", "N2", "N3", "F1", "F2"],
    "FallbackTimeout": ["V1", "V2", "V3", "N1", "N2", "N3", "F1", "T1"],
    "CircuitBreaker": ["V1", "V2", "V3", "N1", "N2", "F1", "F2", "T1", "T2", "T3", "T4", "T5"],
}
CATEGORIES = ["V", "N", "F", "T"]

# Catalog Table 1: Sleepy Test does not apply to RetryService.
SLEEPY_APPLIES = {"Retry": False, "FallbackTimeout": True, "CircuitBreaker": True}

# "confirms the defect" comes from the FallbackTimeoutService defect (Section 6).
CONFIRMS_DEFECT_CLASSES = {"FallbackTimeout"}

# Columns filled in the manual analysis.
METHOD_ANALYSIS_COLUMNS = [
    "assert_count", 
    "assertion_roulette", 
    "assert_multiple", 
    "magic_number",
    "mn_explained_by_comment", 
    "mn_explained_by_test_name", 
    "sleepy_test",
    "eager_test",
    "significant",
    "incorrect_oracle",
    "confirms_defect", 
    "edge_cases"
]

FILE_ANALYSIS_COLUMNS = ["lazy_test", "general_fixture"]

MN_EXPLAINED = ["mn_explained_by_comment", "mn_explained_by_test_name"]

REQUIRED_METHOD_COLUMNS = (["class", "model", "session", "test_method"] + METHOD_ANALYSIS_COLUMNS)
REQUIRED_FILE_COLUMNS = (["class", "model", "session", "total_methods", "has_setup"]  + FILE_ANALYSIS_COLUMNS)

BIN = {"0", "1"}
CONFIRMS_DOMAIN = {"-", "0", "1"}
ALL = "ALL"

# --------------------------------------------------------------------------- io

def read_csv(path):
    """Missing trailing fields are read as empty. Extra fields (more than the
    header) are kept under '__extra__' and reported in the structure check."""
    with open(path, newline="", encoding="utf-8-sig") as fh:
        rows = list(csv.DictReader(fh))
    for i, r in enumerate(rows, start=2):
        extra = r.pop(None, None)
        for k in list(r.keys()):
            r[k] = (r[k] or "").strip()
        r["__line__"] = str(i)
        if extra:
            r["__extra__"] = str(len(extra))
    return rows


def header_of(path):
    with open(path, newline="", encoding="utf-8-sig") as fh:
        return next(csv.reader(fh), [])


def fmt(v):
    if v is None:
        return ""
    if isinstance(v, bool):
        return "1" if v else "0"
    if isinstance(v, float):
        return f"{v:.4f}"
    return str(v)


def write_table(out_dir, name, columns, rows):
    out_dir.mkdir(parents=True, exist_ok=True)
    csv_path = out_dir / f"{name}.csv"
    with open(csv_path, "w", newline="", encoding="utf-8") as fh:
        w = csv.writer(fh)
        w.writerow(columns)
        for r in rows:
            w.writerow([fmt(r.get(c)) for c in columns])
    return csv_path, len(rows)


# ----------------------------------------------------------------- keys

def suite_key(r):
    return (r["model"], r["session"])


def suite_label(key):
    return f"{key[0]}/{key[1]}"


def method_key(r):
    return f"{suite_label(suite_key(r))} / {r['test_method']}"


# ----------------------------------------------------------------- edge cases

def parse_codes(value):
    return [c.strip() for c in value.split(";") if c.strip()]


def edge_problem(value, cls):
    valid = set(EDGE_LINES[cls])
    bad = [c for c in parse_codes(value) if c not in valid]
    return bad or None


# ----------------------------------------------------------------- loading

def find_root(script_dir):
    for d in [script_dir, *script_dir.parents]:
        if all(d.joinpath(*INPUT_SUBPATH, c).is_dir() for c in CLASSES):
            return d
    return None


def load(root):
    data = OrderedDict()
    missing = []
    for cls in CLASSES:
        d = root.joinpath(*INPUT_SUBPATH, cls)
        mpath, fpath = d / METHODS_FILE, d / FILES_FILE
        cls_missing = []
        for p, req in ((mpath, REQUIRED_METHOD_COLUMNS), (fpath, REQUIRED_FILE_COLUMNS)):
            if not p.exists():
                cls_missing.append(f"{p}: file not found")
                continue
            hdr = header_of(p)
            for c in req:
                if c not in hdr:
                    cls_missing.append(f"{p}: missing column '{c}'")
        if cls_missing:
            missing += cls_missing
            continue
        data[cls] = {
            "methods": read_csv(mpath),
            "files": read_csv(fpath),
            "paths": (mpath, fpath),
        }
    if missing:
        print("ERROR: input files/columns missing:")
        for m in missing:
            print("  " + m)
        sys.exit(2)
    return data


# ----------------------------------------------------------------- checks

def print_list(title, items):
    print(f"  {title}: {len(items)}")
    for it in items:
        print(f"    - {it}")


def check_structure(cls, d):
    items = []
    methods, files = d["methods"], d["files"]
    for fname, rows in ((METHODS_FILE, methods), (FILES_FILE, files)):
        for r in rows:
            if "__extra__" in r:
                items.append(f"{fname} line {r['__line__']}: {r['__extra__']} field(s) beyond the header (values may be shifted)")
            if r["model"] == "" or r["session"] == "":
                items.append(f"{fname} line {r['__line__']}: empty model/session")
    for r in methods:
        if r["test_method"] == "":
            items.append(f"{METHODS_FILE} line {r['__line__']}: empty test_method ({method_key(r)})")

    m_suites = OrderedDict((suite_key(r), None) for r in methods)
    f_suites = OrderedDict((suite_key(r), None) for r in files)
    for s in f_suites:
        if s not in m_suites:
            items.append(f"suite {suite_label(s)} in {FILES_FILE} has no rows in {METHODS_FILE}")
    for s in m_suites:
        if s not in f_suites:
            n = sum(1 for r in methods if suite_key(r) == s)
            items.append(f"orphan methods: suite {suite_label(s)} has {n} rows in {METHODS_FILE} but no row in {FILES_FILE}")

    fcount = defaultdict(int)
    for r in files:
        fcount[suite_key(r)] += 1
    for s, n in fcount.items():
        if n > 1:
            items.append(f"suite {suite_label(s)} appears {n} times in {FILES_FILE}")
    seen = defaultdict(int)
    for r in methods:
        seen[(suite_key(r), r["test_method"])] += 1
    for (s, m), n in seen.items():
        if n > 1:
            items.append(f"duplicate method row x{n}: {suite_label(s)} / {m}")

    mcount = defaultdict(int)
    for r in methods:
        mcount[suite_key(r)] += 1
    for r in files:
        tm, n = r["total_methods"], mcount.get(suite_key(r), 0)
        if not tm.isdigit() or int(tm) != n:
            items.append(f"suite {suite_label(suite_key(r))}: total_methods='{tm}' but {n} rows in {METHODS_FILE}")
    return items


def method_domain_issues(cls, r, values):
    """Validate the given values (column -> value). Returns a list of messages."""
    out = []
    k = method_key(r)
    if "assert_count" in values and not values["assert_count"].isdigit():
        out.append(f"{k}: assert_count='{values['assert_count']}' is not a non-negative integer")
    for c in ("assertion_roulette", "assert_multiple", "magic_number"):
        if c in values and values[c] not in BIN:
            out.append(f"{k}: {c}='{values[c]}' not in {{0,1}}")
    mn = values.get("magic_number")
    for c in MN_EXPLAINED:
        if c not in values:
            continue
        v = values[c]
        if mn == "1" and v not in BIN:
            out.append(f"{k}: magic_number=1 but {c}='{v}' not in {{0,1}}")
        if mn == "0" and v != "":
            out.append(f"{k}: magic_number=0 but {c}='{v}' (expected empty)")
    if "sleepy_test" in values:
        v = values["sleepy_test"]
        if SLEEPY_APPLIES[cls] and v not in BIN:
            out.append(f"{k}: sleepy_test='{v}' not in {{0,1}}")
        if not SLEEPY_APPLIES[cls] and v != "":
            out.append(f"{k}: sleepy_test='{v}' but Sleepy Test does not apply to {cls} (expected empty)")
    for c in ("eager_test", "significant", "incorrect_oracle"):
        if c in values and values[c] not in BIN:
            out.append(f"{k}: {c}='{values[c]}' not in {{0,1}}")
    if "confirms_defect" in values and values["confirms_defect"] not in CONFIRMS_DOMAIN:
        out.append(f"{k}: confirms_defect='{values['confirms_defect']}' not in {{-,0,1}}")
    if "edge_cases" in values:
        bad = edge_problem(values["edge_cases"], cls)
        if bad:
            out.append(f"{k}: edge_cases='{values['edge_cases']}' has codes not in the {cls} table: {bad}")
    return out


def file_domain_issues(r, values):
    out = []
    for c in FILE_ANALYSIS_COLUMNS:
        if c in values and values[c] not in BIN:
            out.append(f"{suite_label(suite_key(r))}: {c}='{values[c]}' not in {{0,1}}")
    return out


def check_domain(cls, d):
    items = []
    for r in d["methods"]:
        k = method_key(r)
        if r["class"] != CLASS_COLUMN_VALUE[cls]:
            items.append(f"{k}: class='{r['class']}' (expected {CLASS_COLUMN_VALUE[cls]})")
        items += method_domain_issues(cls, r, {c: r[c] for c in METHOD_ANALYSIS_COLUMNS})
        if "superficial" in r:
            if r["superficial"] not in BIN:
                items.append(f"{k}: superficial='{r['superficial']}' not in {{0,1}}")
            elif r["significant"] in BIN and int(r["superficial"]) + int(r["significant"]) != 1:
                items.append(f"{k}: superficial={r['superficial']} and significant={r['significant']} (expected opposite)")
        if cls not in CONFIRMS_DEFECT_CLASSES and r["confirms_defect"] not in ("", "-"):
            items.append(f"{k}: confirms_defect='{r['confirms_defect']}' but 'confirms the defect' only applies to FallbackTimeout")
        if r["assertion_roulette"] == "1" and r["assert_count"].isdigit() and int(r["assert_count"]) < 2:
            items.append(f"{k}: assertion_roulette=1 but assert_count={r['assert_count']} (catalog: more than one assertion)")
    for r in d["files"]:
        s = suite_label(suite_key(r))
        if r["class"] != CLASS_COLUMN_VALUE[cls]:
            items.append(f"{s}: class='{r['class']}' (expected {CLASS_COLUMN_VALUE[cls]})")
        if r["has_setup"] not in BIN:
            items.append(f"{s}: has_setup='{r['has_setup']}' not in {{0,1}}")
        items += file_domain_issues(r, {c: r[c] for c in FILE_ANALYSIS_COLUMNS})
        if r["has_setup"] == "0" and r["general_fixture"] == "1":
            items.append(f"{s}: general_fixture=1 but has_setup=0 (catalog: no [SetUp], no occurrence)")
    return items


def run_checks(data):
    print("=" * 78)
    print("CHECKS (warnings only; input files are not modified)")
    print("=" * 78)
    titles = [
        ("1. suites without rows / orphan methods / structure", check_structure),
        ("2. values outside the expected domain", check_domain),
    ]
    for cls, d in data.items():
        print(f"\n--- {cls} ---")
        for title, fn in titles:
            print_list(title, fn(cls, d))


# ----------------------------------------------------------------- resolve

def resolve(data):
    """Per class: suites keyed by (model, session); plus blocking domain issues."""
    blocking = []
    resolved = OrderedDict()
    for cls, d in data.items():
        suites = OrderedDict()
        for f in d["files"]:
            vals = {c: f[c] for c in FILE_ANALYSIS_COLUMNS}
            blocking += [f"{cls}: {x}" for x in file_domain_issues(f, vals)]
            key = suite_key(f)
            suites[key] = {"model": f["model"], "session": f["session"],
                           "file": vals, "methods": []}
        for r in d["methods"]:
            key = suite_key(r)
            if key not in suites:
                continue  # orphan: reported in the structure check, not aggregated
            vals = {c: r[c] for c in METHOD_ANALYSIS_COLUMNS}
            blocking += [f"{cls}: {x}" for x in method_domain_issues(cls, r, vals)]
            suites[key]["methods"].append(vals)
        resolved[cls] = suites
    return resolved, blocking


def groups(suites):
    """Yield (model, [suite]) for each model (sorted) and then ALL."""
    by_model = defaultdict(list)
    for s in suites.values():
        by_model[s["model"]].append(s)
    for m in sorted(by_model):
        yield m, by_model[m]
    yield ALL, list(suites.values())


def sorted_suites(suites):
    return sorted(suites.values(), key=lambda x: (x["model"], x["session"]))


def mean(xs):
    xs = [x for x in xs if x is not None]
    return sum(xs) / len(xs) if xs else None


def has_assertion(m):
    return int(m["assert_count"]) > 0


# ----------------------------------------------------------------- tables

def table_totals(resolved):
    rows = []

    def row(cls, model, ss):
        ms = [m for s in ss for m in s["methods"]]
        return {"class": cls, "model": model, "n_suites": len(ss), "n_methods": len(ms),
                "n_methods_without_assertion": sum(1 for m in ms if not has_assertion(m))}

    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            rows.append(row(cls, model, ss))
    rows.append(row(ALL, ALL, [s for suites in resolved.values() for s in suites.values()]))
    return ["class", "model", "n_suites", "n_methods", "n_methods_without_assertion"], rows


# --- RQ2 ---

METHOD_SMELLS = [
    ("assertion_roulette_all", lambda m: m["assertion_roulette"] == "1"),
    ("assertion_roulette_with_assert_multiple", lambda m: m["assertion_roulette"] == "1" and m["assert_multiple"] == "1"),
    ("assertion_roulette_without_assert_multiple", lambda m: m["assertion_roulette"] == "1" and m["assert_multiple"] == "0"),
    ("eager_test", lambda m: m["eager_test"] == "1"),
    ("magic_number_strict", lambda m: m["magic_number"] == "1"),
    ("magic_number_excl_explained",
     lambda m: m["magic_number"] == "1"
     and m["mn_explained_by_comment"] != "1"
     and m["mn_explained_by_test_name"] != "1"),
    ("sleepy_test", lambda m: m["sleepy_test"] == "1"),
]
FILE_SMELLS = [
    ("general_fixture", lambda f: f["general_fixture"] == "1"),
    ("lazy_test", lambda f: f["lazy_test"] == "1"),
]


def smell_applies(cls, smell):
    return not (smell == "sleepy_test" and not SLEEPY_APPLIES[cls])


def rq2_method_smell(cls, s, smell, pred):
    """Per-file values for a method smell. None = not applicable / undefined."""
    considered = [m for m in s["methods"] if has_assertion(m)]
    out = {"n_methods": len(s["methods"]),
           "n_methods_without_assertion": len(s["methods"]) - len(considered),
           "n_methods_considered": None, "n_methods_with_smell": None,
           "ratio_methods_with_smell": None, "present": None}
    if not smell_applies(cls, smell):
        return out
    k = sum(1 for m in considered if pred(m))
    out["n_methods_considered"] = len(considered)
    out["n_methods_with_smell"] = k
    if considered:
        out["ratio_methods_with_smell"] = k / len(considered)
        out["present"] = 1 if k > 0 else 0
    return out


def rq2_file_smell(s, pred):
    return 1 if pred(s["file"]) else 0


def table_rq2_by_suite(resolved):
    cols = ["class", "model", "session", "smell", "unit",
            "n_methods", "n_methods_without_assertion", "n_methods_considered",
            "n_methods_with_smell", "ratio_methods_with_smell", "present"]
    rows = []
    for cls, suites in resolved.items():
        for s in sorted_suites(suites):
            base = {"class": cls, "model": s["model"], "session": s["session"]}
            for smell, pred in METHOD_SMELLS:
                row = dict(base, smell=smell, unit="method")
                row.update(rq2_method_smell(cls, s, smell, pred))
                rows.append(row)
            for smell, pred in FILE_SMELLS:
                rows.append(dict(base, smell=smell, unit="file", present=rq2_file_smell(s, pred)))
    return cols, rows


def table_rq2_ratio_by_model(resolved):
    cols = ["class", "model", "smell", "n_suites", "n_suites_with_ratio",
            "n_methods_considered", "n_methods_with_smell",
            "mean_of_suite_ratios", "pooled_ratio"]
    rows = []
    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            for smell, pred in METHOD_SMELLS:
                row = {"class": cls, "model": model, "smell": smell, "n_suites": len(ss)}
                if smell_applies(cls, smell):
                    per = [rq2_method_smell(cls, s, smell, pred) for s in ss]
                    ratios = [p["ratio_methods_with_smell"] for p in per
                              if p["ratio_methods_with_smell"] is not None]
                    n_c = sum(p["n_methods_considered"] for p in per)
                    n_k = sum(p["n_methods_with_smell"] for p in per)
                    row.update({"n_suites_with_ratio": len(ratios),
                                "n_methods_considered": n_c, "n_methods_with_smell": n_k,
                                "mean_of_suite_ratios": mean(ratios),
                                "pooled_ratio": (n_k / n_c) if n_c else None})
                rows.append(row)
    return cols, rows


def table_rq2_percent_files_by_model(resolved):
    cols = ["class", "model", "smell", "unit", "n_suites", "n_suites_evaluated",
            "n_files_with_smell", "percent_files_with_smell"]
    rows = []
    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            for smell, pred in METHOD_SMELLS:
                row = {"class": cls, "model": model, "smell": smell, "unit": "method",
                       "n_suites": len(ss)}
                if smell_applies(cls, smell):
                    pres = [rq2_method_smell(cls, s, smell, pred)["present"] for s in ss]
                    pres = [p for p in pres if p is not None]
                    row.update({"n_suites_evaluated": len(pres), "n_files_with_smell": sum(pres),
                                "percent_files_with_smell": (100.0 * sum(pres) / len(pres)) if pres else None})
                rows.append(row)
            for smell, pred in FILE_SMELLS:
                pres = [rq2_file_smell(s, pred) for s in ss]
                rows.append({"class": cls, "model": model, "smell": smell, "unit": "file",
                             "n_suites": len(ss), "n_suites_evaluated": len(pres),
                             "n_files_with_smell": sum(pres),
                             "percent_files_with_smell": (100.0 * sum(pres) / len(pres)) if pres else None})
    return cols, rows


# --- RQ3 ---

def rq3_suite(s):
    n = len(s["methods"])
    k = sum(1 for m in s["methods"] if m["significant"] == "1")
    return n, k, (k / n if n else None)


def table_rq3_by_suite(resolved):
    cols = ["class", "model", "session", "n_methods", "n_significant", "ratio_significant"]
    rows = []
    for cls, suites in resolved.items():
        for s in sorted_suites(suites):
            n, k, r = rq3_suite(s)
            rows.append({"class": cls, "model": s["model"], "session": s["session"],
                         "n_methods": n, "n_significant": k, "ratio_significant": r})
    return cols, rows


def table_rq3_by_model(resolved):
    cols = ["class", "model", "n_suites", "n_suites_with_ratio", "n_methods",
            "n_significant", "mean_of_suite_ratios", "pooled_ratio"]
    rows = []
    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            per = [rq3_suite(s) for s in ss]
            n_tot = sum(p[0] for p in per)
            k_tot = sum(p[1] for p in per)
            ratios = [p[2] for p in per if p[2] is not None]
            rows.append({"class": cls, "model": model, "n_suites": len(ss),
                         "n_suites_with_ratio": len(ratios), "n_methods": n_tot,
                         "n_significant": k_tot, "mean_of_suite_ratios": mean(ratios),
                         "pooled_ratio": (k_tot / n_tot) if n_tot else None})
    return cols, rows


# --- RQ4 ---

def rq4_suite(cls, s):
    covered = set()
    for m in s["methods"]:
        covered.update(parse_codes(m["edge_cases"]))
    lines = EDGE_LINES[cls]
    out = {"n_lines": len(lines), "n_covered": sum(1 for l in lines if l in covered)}
    out["ratio_covered"] = out["n_covered"] / out["n_lines"]
    for cat in CATEGORIES:
        cl = [l for l in lines if l[0] == cat]
        kc = sum(1 for l in cl if l in covered)
        out[f"{cat}_lines"] = len(cl)
        out[f"{cat}_covered"] = kc if cl else None
        out[f"{cat}_ratio"] = (kc / len(cl)) if cl else None
    out["covered_lines"] = ";".join(l for l in lines if l in covered)
    out["uncovered_lines"] = ";".join(l for l in lines if l not in covered)
    return out


def table_rq4_by_suite(resolved):
    cols = (["class", "model", "session", "n_lines", "n_covered", "ratio_covered"]
            + [f"{c}_{x}" for c in CATEGORIES for x in ("lines", "covered", "ratio")]
            + ["covered_lines", "uncovered_lines"])
    rows = []
    for cls, suites in resolved.items():
        for s in sorted_suites(suites):
            row = {"class": cls, "model": s["model"], "session": s["session"]}
            row.update(rq4_suite(cls, s))
            rows.append(row)
    return cols, rows


def table_rq4_by_model(resolved):
    cols = (["class", "model", "n_suites", "n_lines", "mean_ratio_covered"]
            + [f"{c}_lines" for c in CATEGORIES]
            + [f"mean_{c}_ratio" for c in CATEGORIES])
    rows = []
    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            per = [rq4_suite(cls, s) for s in ss]
            row = {"class": cls, "model": model, "n_suites": len(ss),
                   "n_lines": len(EDGE_LINES[cls]),
                   "mean_ratio_covered": mean([p["ratio_covered"] for p in per])}
            for c in CATEGORIES:
                row[f"{c}_lines"] = sum(1 for l in EDGE_LINES[cls] if l[0] == c)
                row[f"mean_{c}_ratio"] = mean([p[f"{c}_ratio"] for p in per])
            rows.append(row)
    return cols, rows


def table_oracle(resolved):
    cols = ["class", "model", "n_suites", "n_methods",
            "n_methods_incorrect_oracle", "n_methods_confirms_defect_applicable",
            "n_methods_confirms_defect"]
    rows = []
    for cls, suites in resolved.items():
        for model, ss in groups(suites):
            ms = [m for s in ss for m in s["methods"]]
            applicable = [m for m in ms if m["confirms_defect"] in BIN]
            rows.append({
                "class": cls, "model": model, "n_suites": len(ss), "n_methods": len(ms),
                "n_methods_incorrect_oracle": sum(1 for m in ms if m["incorrect_oracle"] == "1"),
                "n_methods_confirms_defect_applicable": len(applicable),
                "n_methods_confirms_defect": (sum(1 for m in applicable if m["confirms_defect"] == "1")
                                              if applicable else None),
            })
    return cols, rows


# ----------------------------------------------------------------- main

def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--root", default=None, help="folder containing the class folders")
    ap.add_argument("--out", default=None, help="output folder (default: <root>/Evaluation/Manual/aggregated)")
    args = ap.parse_args()

    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except Exception:
        pass

    if args.root:
        root = Path(args.root).resolve()
    else:
        root = find_root(Path(__file__).resolve().parent) or find_root(Path.cwd().resolve())
        if root is None:
            print("ERROR: could not find the class folders; pass --root.")
            sys.exit(2)
    out_dir = Path(args.out).resolve() if args.out else root.joinpath(*OUT_SUBPATH)

    print(f"root:   {root}")
    print(f"output: {out_dir}")
    data = load(root)
    for cls, d in data.items():
        mp, fp = d["paths"]
        print(f"input:  {mp.relative_to(root)} ({len(d['methods'])} rows), "
              f"{fp.relative_to(root)} ({len(d['files'])} rows)")

    run_checks(data)

    resolved, blocking = resolve(data)

    print("\n" + "=" * 78)
    print("TOTALS")
    print("=" * 78)
    tcols, trows = table_totals(resolved)
    print(f"  {'class':<16}{'model':<10}{'n_suites':>9}{'n_methods':>11}{'n_methods_without_assertion':>29}")
    for r in trows:
        print(f"  {r['class']:<16}{r['model']:<10}{r['n_suites']:>9}{r['n_methods']:>11}"
              f"{fmt(r['n_methods_without_assertion']):>29}")

    if blocking:
        print("\n" + "=" * 78)
        print(f"STOPPED: {len(blocking)} value(s) outside the domain; no table was written.")
        print("=" * 78)
        for b in blocking:
            print("  - " + b)
        sys.exit(2)

    tables = [
        ("totals_by_model", (tcols, trows)),
        ("rq2_percent_files_by_model", table_rq2_percent_files_by_model(resolved)),
        ("rq2_by_suite", table_rq2_by_suite(resolved)),
        ("rq2_ratio_by_model", table_rq2_ratio_by_model(resolved)),
        ("rq3_by_suite", table_rq3_by_suite(resolved)),
        ("rq3_by_model", table_rq3_by_model(resolved)),
        ("rq4_by_suite", table_rq4_by_suite(resolved)),
        ("rq4_by_model", table_rq4_by_model(resolved)),
        ("oracle_by_model", table_oracle(resolved)),
    ]
    print("\n" + "=" * 78)
    print("FILES WRITTEN")
    print("=" * 78)
    for name, (cols, rows) in tables:
        c, n = write_table(out_dir, name, cols, rows)
        print(f"  {c}  ({n} rows)")


if __name__ == "__main__":
    main()
