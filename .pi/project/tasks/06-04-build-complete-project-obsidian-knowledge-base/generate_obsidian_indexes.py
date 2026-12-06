from pathlib import Path
import subprocess
import json
import re

root = Path('docs/knowledge')
for directory in ['Project Timeline', 'Long-term Memory', 'Study Notes', 'Sources']:
    (root / directory).mkdir(parents=True, exist_ok=True)


def run(args: list[str]) -> str:
    return subprocess.check_output(args, text=True, encoding='utf-8', errors='replace')


def esc(value: object) -> str:
    return str(value).replace('|', '\\|').replace('\n', ' ')


def commit_area(path: str) -> str:
    if path.startswith('src/Starward.Core'):
        return 'Core'
    if path.startswith('src/Starward/Features/Gacha'):
        return 'Gacha'
    if path.startswith('src/Starward/Features/GameLauncher'):
        return 'Launcher'
    if path.startswith('src/Starward/Features/GameSelector'):
        return 'Selector'
    if path.startswith('src/Starward/Features/GameSetting'):
        return 'Settings'
    if path.startswith('src/Starward/Features/Skland'):
        return 'Skland'
    if path.startswith('src/Starward/Features/ViewHost'):
        return 'Navigation'
    if path.startswith('src/Starward.ContractTests'):
        return 'Contracts'
    if path.startswith(('.trellis/spec', '.pi/project/spec')):
        return 'Specs'
    if path.startswith(('.trellis/tasks', '.pi/project/tasks')):
        return 'Tasks'
    if path.startswith(('.trellis/workspace', '.pi/project/workspace')):
        return 'Journal'
    if path.startswith('src/Starward/Features/Database'):
        return 'Database'
    if path.startswith('src/Starward.RPC'):
        return 'RPC'
    if path.startswith('src/Starward'):
        return 'WinUI App'
    return path.split('/')[0]


commits = []
raw = run(['git', 'log', '--reverse', '--date=short', '--pretty=format:%h%x09%ad%x09%s'])
for line in raw.splitlines():
    if not line.strip():
        continue
    commit_hash, date, subject = line.split('\t', 2)
    files = run(['git', 'show', '--name-only', '--pretty=format:', '--format=', '--no-renames', commit_hash]).splitlines()
    files = [file for file in files if file.strip()]
    areas: list[str] = []
    for file in files:
        area = commit_area(file)
        if area not in areas:
            areas.append(area)
    commits.append({'hash': commit_hash, 'date': date, 'subject': subject, 'files': files, 'areas': areas})

commit_index = [
    '# Commit Index',
    '',
    'Source: `git log --reverse --date=short`. Earliest available commit in this checkout is included; this may not represent upstream project birth before local history was truncated.',
    '',
    '| Date | Commit | Subject | Areas | Files |',
    '| --- | --- | --- | --- | --- |',
]
for commit in commits:
    commit_index.append(f"| {commit['date']} | `{commit['hash']}` | {esc(commit['subject'])} | {esc(', '.join(commit['areas']))} | {len(commit['files'])} |")
(root / 'Sources/Commit Index.md').write_text('\n'.join(commit_index) + '\n', encoding='utf-8')

by_month: dict[str, list[dict]] = {}
for commit in commits:
    by_month.setdefault(commit['date'][:7], []).append(commit)

git_timeline = [
    '# Git Timeline',
    '',
    '## Summary',
    '',
    f"- Commits indexed: {len(commits)}.",
    f"- Earliest visible commit: `{commits[0]['hash']}` ({commits[0]['date']}) -- {commits[0]['subject']}.",
    f"- Latest visible commit: `{commits[-1]['hash']}` ({commits[-1]['date']}) -- {commits[-1]['subject']}.",
    '',
    '## Timeline',
]
for month, rows in by_month.items():
    git_timeline += ['', f'### {month}']
    for commit in rows:
        git_timeline.append(f"- `{commit['date']}` `{commit['hash']}` -- {commit['subject']}")
        git_timeline.append(f"  Areas: {', '.join(commit['areas']) or 'n/a'}.")
(root / 'Project Timeline/Git Timeline.md').write_text('\n'.join(git_timeline) + '\n', encoding='utf-8')

# Task index
tasks = []
seen: set[Path] = set()
paths = list(Path('.pi/project/tasks/archive').glob('*/*/task.json')) + list(Path('.pi/project/tasks').glob('*/task.json'))
for task_json in paths:
    if task_json in seen:
        continue
    seen.add(task_json)
    try:
        data = json.loads(task_json.read_text(encoding='utf-8'))
    except Exception:
        data = {}
    task_dir = task_json.parent
    prd_path = task_dir / 'prd.md'
    goal = ''
    if prd_path.exists():
        text = prd_path.read_text(encoding='utf-8', errors='replace')
        match = re.search(r'## Goal\s+(.+?)(?:\n## |\Z)', text, re.S)
        if match:
            goal = ' '.join(match.group(1).split())[:220]
    tasks.append({
        'created': str(data.get('createdAt') or ''),
        'completed': str(data.get('completedAt') or ''),
        'status': str(data.get('status') or ''),
        'title': str(data.get('title') or data.get('name') or task_dir.name),
        'path': task_dir.as_posix(),
        'goal': goal,
    })
tasks.sort(key=lambda item: (item['created'], item['path']))

task_index = [
    '# Trellis Task Index',
    '',
    'Source: `.pi/project/tasks/` and `.pi/project/tasks/archive/**`. Some older task titles have encoding damage in metadata; use paths and PRDs for canonical detail.',
    '',
    f'- Tasks indexed: {len(tasks)}.',
    '',
    '| Created | Completed | Status | Task | Path |',
    '| --- | --- | --- | --- | --- |',
]
for task in tasks:
    task_index.append(f"| {esc(task['created'])} | {esc(task['completed'])} | {esc(task['status'])} | {esc(task['title'])} | `{task['path']}` |")
task_index += ['', '## Task Goals / Hints', '']
for task in tasks:
    task_index.append(f"- `{task['path']}` -- **{task['title']}**")
    if task['goal']:
        task_index.append(f"  - Goal: {task['goal']}")
(root / 'Sources/Task Index.md').write_text('\n'.join(task_index) + '\n', encoding='utf-8')

by_task_month: dict[str, list[dict]] = {}
for task in tasks:
    key = (task['created'] or 'unknown')[:7]
    by_task_month.setdefault(key, []).append(task)

task_timeline = [
    '# Trellis Task Timeline',
    '',
    '## Summary',
    '',
    f'- Tasks indexed: {len(tasks)}.',
    '- Includes active and archived tasks.',
    '',
]
for month, rows in by_task_month.items():
    task_timeline += [f'## {month}', '']
    for task in rows:
        completed = f" -> {task['completed']}" if task['completed'] and task['completed'] != 'None' else ''
        task_timeline.append(f"- `{task['created']}{completed}` **{task['title']}** -- `{task['status']}`")
        task_timeline.append(f"  `{task['path']}`")
(root / 'Project Timeline/Trellis Task Timeline.md').write_text('\n'.join(task_timeline) + '\n', encoding='utf-8')

specs = sorted(Path('.pi/project/spec').glob('**/*.md'))
spec_index = [
    '# Spec Index',
    '',
    'Source: `.pi/project/spec/**`. Use these as executable contracts; Obsidian notes summarize, specs govern implementation.',
    '',
    '| Layer | File | Purpose hint |',
    '| --- | --- | --- |',
]
for spec in specs:
    layer = spec.relative_to('.pi/project/spec').parts[0]
    title = ''
    try:
        for line in spec.read_text(encoding='utf-8', errors='replace').splitlines():
            if line.startswith('# '):
                title = line[2:].strip()
                break
    except Exception:
        pass
    spec_index.append(f"| {esc(layer)} | `{spec.as_posix()}` | {esc(title)} |")
(root / 'Sources/Spec Index.md').write_text('\n'.join(spec_index) + '\n', encoding='utf-8')

release_timeline = '''# Release and Feature Timeline

This is a curated bridge between raw git commits and Trellis tasks. For exhaustive lists, see [[../Sources/Commit Index|Commit Index]] and [[../Sources/Task Index|Task Index]].

## 2023-2025 - WinUI launcher foundation

- Visible history starts at `aed062e` on 2023-05-05.
- Starward grew as a Windows WinUI/.NET launcher with Core provider clients, launcher utilities, screenshots, gacha records, persistence, localization, packaging, and update flows.
- The existing feature-page and Core-client ownership model became the base for later provider expansion.

## 2026-04 - Trellis and Arknights planning foundation

- Bootstrapped Trellis workflow and Starward-specific specs.
- Cleaned legacy Electron/React template guidance so future tasks target WinUI/.NET reality.
- Planned Arknights as a non-HoYoPlay game family: `GameBiz` identity first, optional/null `GameId`, and explicit capability gates.
- Researched Arknights launcher/install metadata and UI selector exposure.

## 2026-05 - Arknights implementation and Hypergryph platformization

- `cb7cb55` added Arknights gacha support; later commits expanded operator avatars, account-center record model, Xiaoheihe import normalization, pity rules, and PRTS rule correction.
- Hypergryph launcher feed and game registry were introduced (`60f973d`, `d12b481`) and expanded through contract tasks.
- May tasks researched/implemented Arknights package metadata, download, visual assets, repair/predownload boundaries, announcement WebView, screenshot fallback, and feature parity boundaries.
- `95cc2d9` generalized Hypergryph gacha records by game.

## 2026-06 - Multi-server, Endfield, Skland

- `bf7701f` added Hypergryph server switching; task archive captured Google Play Games limits and overlay-vs-package boundary.
- `e756cdb` added incremental patch updates based on official patch metadata.
- `d8a4e12` enabled Endfield launcher backgrounds for verified CN/Bilibili paths.
- `c85f2cd` added Endfield gacha and announcement support; WebView2 environment conflict was diagnosed and fixed in archived task notes.
- `ac8ddf0` added Hypergryph official game settings for Arknights/Endfield official channels.
- `fbe348c` added Skland Arknights profile page.
- `31bc40f` added Endfield CN/Bilibili Skland card-detail support with shared authentication/signing, and `7a4660f` expanded tolerant data projections.

## 2026-07 - Endfield Skland completion and selector boundary

- `939ab04` completed the Endfield Skland desktop master-detail dashboard with page-local module selection and service-owned API-to-display projection.
- `ef3020f` hid Arknights Global from built-in selection, language-family defaults, pinned restoration, and auto-search while preserving `GameBiz.IsKnown()` compatibility.
- Arknights Bilibili remains selectable and uses Skland `channelMasterId == "2"`; official uses `"1"`.
- Trellis archived the Endfield design/redesign tasks, the selector task, and the June memory-summary task after validation.
'''
(root / 'Project Timeline/Release and Feature Timeline.md').write_text(release_timeline, encoding='utf-8')

print(f'Generated {len(commits)} commits, {len(tasks)} tasks, {len(specs)} specs into {root}')
