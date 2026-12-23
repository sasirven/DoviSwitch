---
name: commit
description: >-
  Create clean, atomic Conventional Gitmoji commits matching DoviSwitch's
  Commitizen (cz_light_gitmoji) configuration, with secret/debug checks,
  strict 50/72-char formatting guardrails, and `!:` breaking-change enforcement.
  Use when the user asks to commit changes, draft a commit message, fixup a
  commit, or split a diff into clean commits.
---

# Project Commit (`/commit` — `cz_light_gitmoji`)

Create clean, atomic, low-noise Git commits that pass Commitizen (`cz check`) under this repository's `.cz.toml` (`cz_light_gitmoji`).

## Steps

1. **Inspect repository state** (read-only):
   - Run `git status -sb` and `git diff --staged --stat`.
   - If nothing is staged, inspect `git diff --stat` and untracked files; ask the user what to stage (or stage only task-relevant files if the user explicitly asked to commit everything).
   - Inspect the full staged diff (`git diff --staged`).

2. **Pre-commit audit (fail fast on issues)**:
   - **Secrets check:** Flag any `.env`, API keys, tokens, private keys, or credentials. Never commit them.
   - **Debug leftovers:** Flag stray debug prints, temporary `TODO`, or commented-out blocks.
   - **Atomicity check:** If the diff mixes unrelated concerns (e.g., an unrelated refactor + a bug fix + CI changes), suggest splitting into separate atomic commits before proceeding.

3. **Draft the commit message (strict `cz_light_gitmoji` guardrails)**:
   - **Format:** `<type>[optional (<scope>)][!]: <gitmoji> <subject>`
   - **Breaking changes (CRITICAL):**
     - **Always** mark breaking changes with `!` right before `:` on a bump-eligible header (`feat(cli)!: ✨ ...`, `refactor(core)!: ♻️ ...`, `fix!: 🐛 ...`, `hotfix!: 🚑️ ...`, `perf!: ⚡️ ...`, `dep-bump!: ⬆️ ...`).
     - **Never** rely on a footer-only `BREAKING CHANGE:` — `cz_light_gitmoji`'s `bump_pattern` only inspects the header line (`^((BREAKING[\-\ ]CHANGE|feat|fix|hotfix|refactor|perf|dep-bump)(\(.+\))?!?):`), so a footer without `!:` will not trigger a MAJOR bump, and non-bump types like `docs!:` or `chore!:` will not bump either.
     - If helpful, you may still briefly explain the migration impact in the body, wrapped at 72 chars.
   - **Types, canonical gitmojis, and SemVer bump impact:**
     - **MAJOR:** `feat!:`, `fix!:`, `hotfix!:`, `refactor!:`, `perf!:`, `dep-bump!:` (including on `0.x.y`, since `bump_map_major_version_zero` mirrors `bump_map`).
     - **MINOR:** `feat` (`✨`)
     - **PATCH:** `fix` (`🐛`), `hotfix` (`🚑️`), `refactor` (`♻️`), `perf` (`⚡️`), `dep-bump` (`⬆️`)
     - **No bump:** `docs` (`📝`), `test` (`✅`), `build` (`👷` add/update CI/build), `ci` (`💚` fix CI build), `style` (`🎨`), `config` (`🔧`), `chore` (`🧹`), `dump` (`🔥`), `revert` (`⏪️`), `init` (`🎉`), `dep-add` (`➕`), `dep-rm` (`➖`), `dep-drop` (`⬇️`), `ignore` (`🙈`), `logs-add` (`🔊`), `logs-rm` (`🔇`), `lang` (`🌐`), `merge` (`🔀`)
     - Reserved for automated releases: `bump` (`🔖`).
   - **Gitmoji requirement:** `<gitmoji>` is **required** by `cz_light_gitmoji`'s validation regex (`PATTERN_REQUIRED`), followed by a single space.
   - **Scope:** optional lowercase kebab-case noun (`cli`, `watcher`, `config`, `display`, `etw`, `agents`), no spaces.
   - **Subject line:**
     - **Must start with a lowercase letter** immediately after `<gitmoji> ` (enforced by `cz_light_gitmoji`'s regex `(?![\sA-Z])`).
     - Imperative mood (`add`, `fix`, `remove` — not `added` or `fixes`), no trailing period or trailing space.
     - **≤ 50 characters preferred**, **72 characters hard maximum** (entire header line).
   - **Body (anti-verbosity rule):**
     - **Omit the body by default** when the subject line is self-explanatory.
     - Only include a body when there is non-obvious context a future maintainer cannot infer from the diff (e.g., *why* a workaround exists or migration notes for a `!:` breaking change).
     - Keep it to 2–4 short lines/bullets max; never mechanically narrate file names or the diff.
     - **Wrap every body line at 72 characters hard maximum.**
   - **Trailers:** Do **not** add AI co-author trailers (`Co-Authored-By: ...`) unless explicitly requested.

4. **Confirm, commit, and verify**:
   - Show the staged file list, proposed commit message, and confirm subject length (`<= 50` preferred, `<= 72` max).
   - Unless the user explicitly asked to commit immediately, wait for approval before running `git commit`.
   - After committing, run `git log -1 --stat` and, if `cz` is installed, verify with `cz check --rev-range HEAD~1..HEAD`.
