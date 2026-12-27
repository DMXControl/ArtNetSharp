"""Draws the badges of the README and the coverage page from the results of a test run.

Usage: ci_report.py <directory with the results> <output directory> <assembly> [<assembly> ...]
Reads every .trx file and the first coverage.cobertura.xml, writes tests.svg, coverage.svg and coverage.md.
Only the lines of the named assemblies are counted.
"""
import collections
import os
import pathlib
import posixpath
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

GREEN, YELLOW_GREEN, YELLOW, RED = "#4c1", "#a4a61d", "#dfb317", "#e05d44"

results, output, assemblies = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2]), set(sys.argv[3:])
output.mkdir(parents=True, exist_ok=True)


def badge(name, label, text, color):
    left, right = 10 + 7 * len(label), 10 + 7 * len(text)
    width = left + right
    (output / name).write_text(f"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="20" role="img" aria-label="{label}: {text}">
<title>{label}: {text}</title>
<clipPath id="r"><rect width="{width}" height="20" rx="3"/></clipPath>
<g clip-path="url(#r)"><rect width="{left}" height="20" fill="#555"/><rect x="{left}" width="{right}" height="20" fill="{color}"/></g>
<g fill="#fff" text-anchor="middle" font-family="Verdana,DejaVu Sans,sans-serif" font-size="11">
<text x="{left / 2}" y="14">{label}</text><text x="{left + right / 2}" y="14">{text}</text></g>
</svg>
""", encoding="utf-8")


def percent(part, whole):
    return f"{100 * part / whole:.1f} %" if whole else "–"


# Tests
outcomes = collections.Counter()
for trx in results.rglob("*.trx"):
    for result in ET.parse(trx).getroot().iterfind(".//{*}UnitTestResult"):
        outcomes[result.get("outcome")] += 1
if not outcomes:
    sys.exit(f"No test results in {results}")
passed, skipped = outcomes["Passed"], outcomes["NotExecuted"]
failed = sum(outcomes.values()) - passed - skipped
tests = ", ".join(f"{count} {name}" for count, name in ((failed, "failed"), (passed, "passed"), (skipped, "skipped")) if count)
badge("tests.svg", "tests", tests, RED if failed else GREEN)

# Coverage. The same line can be listed several times (partial, generic and async code), it counts once
reports = sorted(results.rglob("coverage.cobertura.xml"))
if not reports:
    sys.exit(f"No coverage.cobertura.xml in {results}")
root = ET.parse(reports[0]).getroot()
sources = [source.text or "" for source in root.iter("source")]
tracked = set(subprocess.run(["git", "ls-files"], capture_output=True, text=True, check=True).stdout.splitlines())


def in_repository(filename):
    """The path in the repository, or None for generated code"""
    for candidate in [filename] + [f"{source}/{filename}" for source in sources]:
        parts = [part for part in re.split(r"[\\/]+", candidate) if part]
        for start in range(len(parts)):
            path = "/".join(parts[start:])
            if "/" in path and path in tracked:
                return path
    return None


files = collections.defaultdict(dict)
found = set()
for package in root.iter("package"):
    if package.get("name") not in assemblies:
        continue
    found.add(package.get("name"))
    for cls in package.iter("class"):
        lines = files[cls.get("filename")]
        for line in cls.iter("line"):
            hit, covered, branches = lines.get(line.get("number"), (False, 0, 0))
            condition = re.search(r"\((\d+)/(\d+)\)", line.get("condition-coverage") or "")
            if condition:
                covered, branches = max(covered, int(condition[1])), max(branches, int(condition[2]))
            lines[line.get("number")] = (hit or int(line.get("hits")) > 0, covered, branches)
if found != assemblies or not any(files.values()):
    sys.exit(f"Not in the report: {', '.join(sorted(assemblies - found)) or 'any line'}")


def count(lines):
    return [sum(hit for hit, _, _ in lines), len(lines), sum(c for _, c, _ in lines), sum(b for _, _, b in lines)]


folders = collections.defaultdict(list)
for filename, lines in files.items():
    if lines:
        path = in_repository(filename)
        folders[posixpath.dirname(path) if path else "Generated code"].append((path, filename, count(list(lines.values()))))
total = [sum(column) for column in zip(*(counts for rows in folders.values() for _, _, counts in rows))]
share = 100 * total[0] / total[1]
badge("coverage.svg", "coverage", f"{int(share)}%", next(
    color for limit, color in ((80, GREEN), (60, YELLOW_GREEN), (40, YELLOW), (0, RED)) if share >= limit))

repository, commit = os.environ.get("GITHUB_REPOSITORY", ""), os.environ.get("GITHUB_SHA", "")
url = f"https://github.com/{repository}"
summary = [
    f"Tests: {tests}",
    f"Lines: {percent(total[0], total[1])} ({total[0]} of {total[1]})",
    f"Branches: {percent(total[2], total[3])} ({total[2]} of {total[3]})",
]
page = [f"# Coverage of {', '.join(sorted(assemblies))}", "", f"Measured by the CI for [{commit[:7]}]({url}/commit/{commit}).", ""]
page += [f"- {line}" for line in summary] + [""]
for folder, rows in sorted(folders.items()):
    counts = [sum(column) for column in zip(*(row[2] for row in rows))]
    page += [f"<details><summary><b>{folder}</b> – {percent(counts[0], counts[1])} of {counts[1]} lines</summary>", "",
             "| File | Lines | Covered | Branches |", "|---|---:|---:|---:|"]
    for path, filename, c in sorted(rows, key=lambda row: (row[2][0] / row[2][1], row[1])):
        name = re.split(r"[\\/]", filename)[-1].replace("|", "\\|")
        link = f"[{name}]({url}/blob/{commit}/{path.replace(' ', '%20')})" if path else f"`{name}`"
        page.append(f"| {link} | {c[1]} | {percent(c[0], c[1])} | {percent(c[2], c[3])} |")
    page += ["", "</details>", ""]
(output / "coverage.md").write_text("\n".join(page), encoding="utf-8")
print("\n".join(f"- {line}" for line in summary))
