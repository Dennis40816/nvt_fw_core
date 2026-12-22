# Copyright (c) 2026 Dennis Liu. All rights reserved.
"""Duplicate-code ratchet: exact C# token runs under src/ may only go down.

It supports the rule to reuse code or extract the shared part. Python standard library and git only.

  python -I -X utf8 dup_ratchet.py --repo nfc --root <checkout>              check the working tree
  python -I -X utf8 dup_ratchet.py --repo nfc --root <clone> --ref origin/1.3.0
  ... --update    write a lower baseline (never raises it)
  ... --report groups.json    write every duplicated group

Exit codes: 0 exact baseline (or lowered with --update), 1 debt mismatch, 2 cannot compare.
It sees copy and paste only. A second implementation that is written differently is not found;
an architecture test per shared concept covers that.
"""
import argparse
import itertools
import json
import re
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

CONFIG = {'version': 1, 'kind': 'cs', 'folder': 'src', 'minimum_tokens': 75, 'metric': 'duplicated tokens, every copy counted'}
SKIP = re.compile(r'(^|/)(bin|obj)/|\.(g|g\.i|designer)\.cs$', re.IGNORECASE)
TOKEN = re.compile(r'//[^\n]*|/\*[\s\S]*?\*/|(?:\$@|@\$|@)"(?:""|[^"])*"|\$?"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|@?[^\W\d]\w*|\d[\w.]*|>>>=|>>>|>>=|<<=|\?\?=|=>|==|!=|<=|>=|&&|\|\||\?\?|\?\.|::|\+\+|--|<<|>>|[+*/%&|^!~=-]=?|[^\s]')
USING = re.compile(r'(?:global )?using (?:static )?(?:@?\w+ = )?(?:global :: )?@?\w+(?: (?:\.|::) @?\w+)* ;\Z')


def tokens_of(text):
    """Tokens and their line spans, without comments and using directives."""
    values, lines, pos, line = [], [], 0, 1
    while pos < len(text):
        if text[pos].isspace():
            line += text[pos] == '\n'
            pos += 1
            continue
        raw = re.match(r'\$*"{3,}', text[pos:pos + 100])
        if raw:
            delimiter = '"' * raw.group().count('"')
            end = text.find(delimiter, pos + raw.end())
            end = len(text) if end < 0 else end + len(delimiter)
        else:
            end = TOKEN.match(text, pos).end()
        value = text[pos:end]
        if not value.startswith(('//', '/*')):
            values.append(value)
            lines.append((line, line + value.count('\n')))
        line += value.count('\n')
        pos = end
    out, locations, i = [], [], 0
    while i < len(values):
        if values[i] in ('using', 'global'):
            j = i
            while j < min(i + 80, len(values)) and values[j] not in (';', '{', '}'):
                j += 1
            head = values[i:j]
            if head and head[0] == 'global':
                head = head[1:]
            head = head[1:]
            if head and head[0] == 'unsafe':
                head = head[1:]
            alias = len(head) > 2 and re.fullmatch(r'@?\w+', head[0]) and head[1] == '='
            static = bool(head and head[0] == 'static')
            if j < len(values) and values[j] == ';' and (alias or static or USING.fullmatch(' '.join(values[i:j + 1]))):
                i = j + 1
                continue
        out.append(values[i])
        locations.append(lines[i])
        i += 1
    return out, locations


def duplicated_groups(sources, minimum):
    """sources: list of (path, text). Returns maximal duplicated token runs."""
    tokens, owners, offsets, locations, vocabulary = [], [], [], [], {}
    windows = defaultdict(list)
    mask, base = (1 << 64) - 1, 1000003
    power = pow(base, minimum - 1, 1 << 64)
    for file_id, (_, text) in enumerate(sources):
        values, lines = tokens_of(text)
        ids = [vocabulary.setdefault(v, len(vocabulary) + 1) for v in values]
        start, h = len(tokens), 0
        locations.append(lines)
        tokens.extend(ids + [-file_id - 1])  # a unique end mark stops a run at the file end
        owners.extend([file_id] * (len(ids) + 1))
        offsets.extend(range(len(ids) + 1))
        for i, token in enumerate(ids):
            if i >= minimum:
                h = (h - ids[i - minimum] * power) & mask
            h = (h * base + token) & mask
            if i >= minimum - 1:
                windows[h].append(start + i - minimum + 1)
    matches = defaultdict(set)
    for positions in windows.values():
        for a, b in itertools.combinations(positions, 2):
            if offsets[a] and offsets[b] and tokens[a - 1] == tokens[b - 1]:
                continue  # an earlier start covers this pair
            if tokens[a:a + minimum] != tokens[b:b + minimum]:
                continue
            length = minimum
            while tokens[a + length] == tokens[b + length] and tokens[a + length] > 0:
                length += 1
            if owners[a] == owners[b] and a + length > b:
                length = b - a  # back-to-back copies: keep the part that does not overlap
                if length < minimum:
                    continue
            matches[tuple(tokens[a:a + length])].update((a, b))
    covered, groups = defaultdict(list), []
    for key, positions in sorted(matches.items(), key=lambda m: (-len(m[0]), sorted(m[1]))):
        size = len(key)
        if all(any(s <= p and p + size <= e for s, e in covered[owners[p]]) for p in positions):
            continue
        occurrences = []
        for p in sorted(positions):
            f, local = owners[p], offsets[p]
            occurrences.append({'file': sources[f][0], 'start_line': locations[f][local][0],
                                'end_line': locations[f][local + size - 1][1],
                                'start_token': local, 'end_token': local + size})
            covered[f].append((p, p + size))
        groups.append({'tokens': size, 'occurrences': occurrences})
    return groups


def units_per_file(groups):
    """Duplicated tokens per file; a token in two groups counts once."""
    spans = defaultdict(list)
    for group in groups:
        for o in group['occurrences']:
            spans[o['file']].append((o['start_token'], o['end_token']))
    result = {}
    for path, intervals in sorted(spans.items()):
        total, end = 0, 0
        for start, stop in sorted(intervals):
            total += max(0, stop - max(start, end))
            end = max(end, stop)
        result[path] = total
    return result


def git(root, *args, data=None):
    return subprocess.run(['git', '-C', str(root), *args], input=data, check=True, capture_output=True).stdout


def read_sources(root, ref):
    folder = CONFIG['folder']
    listing = (git(root, 'ls-tree', '-r', '-z', '--name-only', ref, '--', folder) if ref
               else git(root, 'ls-files', '-z', '--cached', '--others', '--exclude-standard', '--', folder))
    paths = sorted(p for p in listing.decode('utf-8').split('\0') if p.endswith('.cs') and not SKIP.search(p))
    if not ref:
        return [(p, (Path(root) / p).read_text(encoding='utf-8-sig')) for p in paths if (Path(root) / p).is_file()]
    out = git(root, 'cat-file', '--batch', data=''.join(f'{ref}:{p}\n' for p in paths).encode('utf-8'))
    sources, pos = [], 0
    for path in paths:
        eol = out.index(b'\n', pos)
        size = int(out[pos:eol].split()[2])
        sources.append((path, out[eol + 1:eol + 1 + size].decode('utf-8-sig')))
        pos = eol + size + 2
    return sources


def load_baseline(text):
    def reject(name):  # NaN would make every size comparison false
        raise ValueError(f'{name} is not a baseline number')

    return json.loads(text, parse_constant=reject)


def main():
    cli = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    cli.add_argument('--repo', required=True, help='key in the baseline file: nfc, core or nfh')
    cli.add_argument('--root', required=True, help='a checkout, or any clone together with --ref')
    cli.add_argument('--ref')
    cli.add_argument('--baseline', help='defaults to <root>/eng/code-health/dup-baseline.json')
    cli.add_argument('--base-ref', help='compare the baseline with the merge base of HEAD and this ref')
    cli.add_argument('--update', action='store_true')
    cli.add_argument('--report')
    args = cli.parse_args()

    baseline_path = Path(args.baseline) if args.baseline else Path(args.root) / 'eng/code-health/dup-baseline.json'
    stored = load_baseline(baseline_path.read_text(encoding='utf-8')) if baseline_path.exists() else {'config': CONFIG, 'repos': {}}
    if stored['config'] != CONFIG:
        print('cannot compare: the baseline was written with another configuration', file=sys.stderr)
        return 2
    old = stored['repos'].get(args.repo)
    if args.base_ref:
        base = git(args.root, 'merge-base', 'HEAD', args.base_ref).decode().strip()
        git_root = Path(git(args.root, 'rev-parse', '--show-toplevel').decode().strip()).resolve()
        relative = baseline_path.resolve().relative_to(git_root).as_posix()
        if git(args.root, 'ls-tree', '--name-only', base, '--', relative):
            allowed = load_baseline(git(args.root, 'show', f'{base}:{relative}').decode('utf-8'))
            if allowed['config'] != CONFIG:
                print('cannot compare: the base baseline was written with another configuration', file=sys.stderr)
                return 2
            previous = allowed['repos'].get(args.repo)
            if previous and not old:
                print('cannot compare: the repository baseline at the base ref is missing from the working baseline', file=sys.stderr)
                return 2
            if old and previous and old['tokens'] > previous['tokens']:
                print(f"{relative}: baseline {old['tokens']} exceeds base baseline {previous['tokens']}; the baseline may only go down.")
                return 1
    sources = read_sources(args.root, args.ref)
    if not sources:
        print(f"cannot compare: no C# files under {CONFIG['folder']}/", file=sys.stderr)
        return 2
    groups = duplicated_groups(sources, CONFIG['minimum_tokens'])
    files = units_per_file(groups)
    total = sum(files.values())
    if args.report:
        Path(args.report).write_text(json.dumps(groups, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
    commit = git(args.root, 'rev-parse', args.ref or 'HEAD').decode().strip()
    summary = f'{args.repo}: {total} duplicated tokens in {len(groups)} groups, {len(sources)} files'

    if old and total > old['tokens']:
        print(f"{summary}; baseline {old['tokens']}: ABOVE by {total - old['tokens']}")
        grown = sorted(((n - old['files'].get(p, 0), p) for p, n in files.items() if n > old['files'].get(p, 0)), reverse=True)
        for delta, path in grown[:20]:
            where = [o for g in groups for o in g['occurrences'] if o['file'] == path]
            spans = ', '.join(sorted({f"{o['start_line']}-{o['end_line']}" for o in where}))
            print(f'  +{delta} {path} (lines {spans})')
        print('Reuse the existing code or extract the shared part. The baseline is never raised by this tool.')
        return 1
    if not old and not args.update:
        print(f'{summary}; no baseline for this repository', file=sys.stderr)
        return 2
    if old and total < old['tokens'] and not args.update:
        print(f"{summary}; baseline {old['tokens']}: BELOW by {old['tokens'] - total}")
        print('Fixes must lower the duplicate-code baseline in the same change; run repo-health.ps1 -Mode LowerBaseline and include eng/code-health/dup-baseline.json.')
        return 1
    print(f"{summary}; baseline {old['tokens'] if old else 'none'}: ok")
    if args.update and (not old or total < old['tokens']):
        stored['repos'][args.repo] = {'tokens': total, 'commit': commit, 'files': files}
        baseline_path.write_bytes((json.dumps(stored, ensure_ascii=False, indent=1) + '\n').encode('utf-8'))
        print(f'baseline written: {total}')
    return 0


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        print(f'cannot compare: {error}', file=sys.stderr)
        sys.exit(2)
