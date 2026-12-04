"""Enforce OpenCover sequence coverage and optionally export Cobertura badge metrics."""
import argparse
import os
import sys
from pathlib import Path
import defusedxml.ElementTree as ET

def cobertura_metrics(directory):
    reports = sorted(directory.rglob('coverage.cobertura.xml'))
    if not reports:
        sys.exit('Missing Cobertura coverage report')
    totals = {'lines': [0, 0], 'branches': [0, 0]}
    for report in reports:
        root = ET.parse(report, forbid_dtd=True).getroot()
        if root.tag != 'coverage':
            sys.exit(f'Invalid Cobertura root: {report}')
        for metric, counts in totals.items():
            covered = int(root.attrib[f'{metric}-covered'])
            total = int(root.attrib[f'{metric}-valid'])
            if not 0 <= covered <= total:
                sys.exit(f'Invalid Cobertura {metric} totals: {report}')
            counts[0] += covered
            counts[1] += total
    if any(total == 0 for _, total in totals.values()):
        sys.exit('Cobertura metrics must contain lines and branches')
    return totals


parser = argparse.ArgumentParser()
parser.add_argument('directory', type=Path)
parser.add_argument('minimum', type=float)
parser.add_argument('--cobertura-badges', action='store_true')
args = parser.parse_args()
reports = list(args.directory.rglob('coverage.opencover.xml'))
if not reports:
    sys.exit('Missing OpenCover coverage report')
visited = total = 0
for report in reports:
    summary = ET.parse(report, forbid_dtd=True).getroot().find('Summary')
    if summary is None:
        sys.exit(f'Missing coverage summary: {report}')
    visited += int(summary.attrib['visitedSequencePoints'])
    total += int(summary.attrib['numSequencePoints'])
if total <= 0 or visited < 0 or visited > total:
    sys.exit('Invalid coverage totals')
coverage = 100 * visited / total
message = f'Sequence coverage: {coverage:.2f}% ({visited}/{total}); minimum: {args.minimum:g}%'
print(message)
if os.environ.get('GITHUB_STEP_SUMMARY'):
    with open(os.environ['GITHUB_STEP_SUMMARY'], 'a', encoding='utf-8') as output:
        output.write(message + '\n')
if coverage < args.minimum:
    sys.exit(1)
outputs = {'coverage_percentage': visited * 100 // total}
if args.cobertura_badges:
    for metric, (covered, total) in cobertura_metrics(args.directory).items():
        outputs[f'coverage_{metric}'] = covered * 100 // total
        print(f'Cobertura {metric}: {outputs[f"coverage_{metric}"]}% ({covered}/{total})')
if os.environ.get('GITHUB_OUTPUT'):
    with open(os.environ['GITHUB_OUTPUT'], 'a', encoding='utf-8') as output:
        for key, value in outputs.items():
            output.write(f'{key}={value}\n')
