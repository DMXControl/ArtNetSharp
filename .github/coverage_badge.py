"""Draws the coverage badge of the README from a Cobertura report.

Usage: coverage_badge.py <directory with the report> <badge.svg> <assembly> [<assembly> ...]
Only the lines of the named assemblies are counted.
"""
import pathlib
import sys
import xml.etree.ElementTree as ET

directory, badge, assemblies = sys.argv[1], sys.argv[2], set(sys.argv[3:])
reports = sorted(pathlib.Path(directory).rglob("coverage.cobertura.xml"))
if not reports:
    sys.exit(f"No coverage.cobertura.xml in {directory}")

# The same line can be listed several times (partial, generic and async code), it counts once
lines = {}
found = set()
for package in ET.parse(reports[0]).getroot().iter("package"):
    if package.get("name") not in assemblies:
        continue
    found.add(package.get("name"))
    for cls in package.iter("class"):
        for line in cls.iter("line"):
            key = (cls.get("filename"), line.get("number"))
            lines[key] = lines.get(key, False) or int(line.get("hits")) > 0
if found != assemblies or not lines:
    sys.exit(f"Not in the report: {', '.join(sorted(assemblies - found)) or 'any line'}")

percent = 100 * sum(lines.values()) / len(lines)
text = f"{int(percent)}%"
color = next(c for limit, c in ((80, "#4c1"), (60, "#a4a61d"), (40, "#dfb317"), (0, "#e05d44")) if percent >= limit)
left, right = 62, 12 + 8 * len(text)
width = left + right
pathlib.Path(badge).write_text(f"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="20" role="img" aria-label="coverage: {text}">
<title>coverage: {text}</title>
<clipPath id="r"><rect width="{width}" height="20" rx="3"/></clipPath>
<g clip-path="url(#r)"><rect width="{left}" height="20" fill="#555"/><rect x="{left}" width="{right}" height="20" fill="{color}"/></g>
<g fill="#fff" text-anchor="middle" font-family="Verdana,DejaVu Sans,sans-serif" font-size="11">
<text x="{left / 2}" y="14">coverage</text><text x="{left + right / 2}" y="14">{text}</text></g>
</svg>
""", encoding="utf-8")
print(f"Coverage of {', '.join(sorted(assemblies))}: {percent:.2f} % ({sum(lines.values())} of {len(lines)} lines)")
