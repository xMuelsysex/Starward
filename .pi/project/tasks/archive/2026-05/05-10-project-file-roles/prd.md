# analyze: Starward project file roles

## Goal

Explain the Starward repository structure and the role of each relevant source, configuration, documentation, resource, and build file so the user can quickly understand how the project is organized and where responsibilities live.

## What I already know

* The user requested a detailed project interpretation in Chinese.
* Starward is a WinUI 3/.NET launcher project with multiple subprojects under `src/`.
* The repository currently has uncommitted work; this task is read-only analysis except for Trellis notes/report artifacts.

## Assumptions

* Generated build outputs such as `bin/`, `obj/`, `.git/`, and `node_modules/` should be summarized by directory instead of explained file-by-file.
* Source files, project files, docs, workflow/config files, resources, and scripts should be covered at useful granularity.

## Requirements

* Provide a layered overview of the project.
* Explain the purpose of major directories and projects.
* Explain the role of individual important files and file families.
* Call out entry points, dependency flow, and where to look for common changes.
* Keep the final response readable and link to any generated detailed report.

## Acceptance Criteria

* [ ] Main app, Core, RPC, setup/build, launcher, language, docs/config, and resources are covered.
* [ ] Excludes or summarizes generated/vendor folders explicitly.
* [ ] Final answer is in Chinese and concise enough to scan.

## Technical Notes

* Root files inspected: `README.md`, solution/project layout, top-level docs/config/build scripts.
* Analysis will use read-only subagents for parallel exploration where helpful.
