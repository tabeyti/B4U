# Engineering Guide (AGENTS)

This document defines the engineering rules for `B4U`. It is authoritative for all new work in this repository.

## 1) Current Repository Phase

The repository is in an early project phase. Keep the tracked surface aligned with the active milestone.

## 2) Engineering Rules

- Keep commits coherent and reviewable.
- Keep public docs and commit messages focused on product and repository changes.
- Do not add planning scratch notes, personal logs, or internal debris to the tracked tree.
- Major milestone commits require maintainer approval before finalization.

## 3) Target Project Shape

The intended repository structure is:

- `B4U/` - desktop application
- `B4U.Core/` - shared core library
- `B4U.Perforce/` - Perforce integration library
- `B4U.Tests/` - tests

## 4) Architecture Principles

- Apply SOLID strictly.
- Keep MVVM boundaries strict once UI code exists.
- Prefer composition over inheritance unless framework constraints require otherwise.
- Keep business logic out of views and code-behind.
- Avoid reflection when a direct or generated approach is available.
- Add tests with the milestone that introduces behavior worth testing.

## 5) Planned Architecture Rules

Once the relevant code is added:

- UI depends on presentation; presentation depends on domain and services.
- Domain and infrastructure must not depend on Avalonia UI types.
- All Perforce operations go through a dedicated service layer.
- Cross-tool orchestration belongs in a coordination layer, not in individual views.

## 6) Documentation Rules

- `README.md` must describe the current repository state truthfully.
- Licensing and redistribution notes must stay explicit from the start.
- Internal work logs, scratch plans, and stale private notes do not belong in this repository.

## 7) Validation Rules

Before a milestone is considered ready:

- `git status` must be clean
- only milestone-appropriate files may be present
- no tracked `bin/`, `obj/`, `.vs/`, temp files, logs, or vendor binaries may be present
- CI and docs must match the current repository surface

## 8) Naming Rules

- Source and repository identity: `B4U`
- Shipped application identity: `B4U Submit`

Use `B4U` for code, namespaces, projects, and documentation unless the text is explicitly user-facing product branding.
