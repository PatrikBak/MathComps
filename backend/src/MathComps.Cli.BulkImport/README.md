# Bulk Import CLI

Imports authored problem drafts into the database and image storage. A single-command tool: pass it draft folders. A plain run is a dry run, reporting what the import would do and keeping nothing; `--write` does the import.

The draft format lives in [the draft format reference](../../../web/scripts/PREFLIGHT_README.md), which owns the folder layout, `_meta.yaml`, the image rules and the embargo field.

## How It Works

Each folder is checked on its own terms first:

- **Preflight** — the `web/` TypeScript preflight (`npm run draft:preflight`) reads the folder and reports any format, markdown or image problem.
- **Figures** — every referenced image must size cleanly, the same read the import performs.
- **Tag slugs** — a slug a `pN.yaml` lists twice, in any spelling, is a warning.
- **Registry** — every competition on the path must be registered in the shared taxonomy and carry both names in every locale, and the last one must be a leaf.

A folder with an error here never reaches the database. A clean one is imported in one transaction: the taxonomy and its sort order, the round, the problems, their texts, authors and tags, and a pool problem's proposal. Only texts whose content changed are rewritten.

On the way the import collects every reason the database refuses the draft: a gap in the round's numbering, a new problem without its `pN.yaml` or without an original text, a second original, a hosted round's announced problem count or embargo, a tag slug no tag in the `tags` table goes by, and [the pool's own checks](#filling-the-pool). The report lists every refusal at once. A stored taxonomy node the registry can't place is the one refusal that stops the import before the rest are checked.

A dry run is the same import, rolled back before it commits and before any figure uploads, so a clean dry run of a folder is a clean import of it into the database as it stands. A real run (`--write`) uploads the figures to R2 once the import is known to land, then commits. The import rewrites each figure ref to the `media:` key the site resolves, stamped with the figure's size. The key ends in a hash of the figure's bytes, so a redrawn figure gets a new URL, and its re-import rewrites every text showing it.

Image uploads are deduplicated against a gitignored ledger per bucket (`data/problems/.r2-uploads/<bucket>.json`) mapping each storage key to a hash of the bytes last pushed under it. The report's `Images` line counts what was uploaded and skipped; delete a bucket's ledger to force a fresh upload of everything to it.

The figures go to the dev bucket the user secrets name. `--publish` sends them to prod's and needs prod's keys in the environment, which the scripts writing prod load (`invoke-tool.sh -e prod bulk-import` passes the flag itself). A run whose flag and keys disagree refuses to start.

## Usage

Run from the repo root. Draft folders go as paths and/or globs, the wildcard matching sibling directories only. Match more than one and each folder gets its own report block, with a tally at the end.

```bash
# dry-run one folder: every check, nothing kept
dotnet run --project backend/src/MathComps.Cli.BulkImport -- ./my-draft
# import every sibling folder the glob matches
dotnet run --project backend/src/MathComps.Cli.BulkImport -- 'data/problems/skmo-2025-*' --write
```

The report lists every problem the import creates, with its languages, every problem it updates, and every text it adds or overwrites on an existing problem. Texts it leaves unchanged collapse into one count. A passing folder also prints the `Problems:` line, and a real run the `Images:` line, above its verdict.

Each folder is its own transaction, so a refused or crashed folder writes nothing to the database and the batch moves on. A path or glob that matches no folder stops the run before any folder is touched. Exits `0` only when every folder passed (or imported), `1` otherwise.

## Embargoing a round

A `visibleSince` in `_meta.yaml` holds a round back until the instant it names, and the draft owns the field: re-importing without it lifts a stored embargo.

On a round a hosted group runs, the embargo stops being the draft's to move: the import refuses unless the draft's `visibleSince` equals the instant already stored on the round (`hosted-embargo`), and the refusal names that instant. Declaring the group stamps it from its `closesAt`, but the check reads the stored value, not the manifest.

A `solutionsVisibleSince` holds back the solutions alone. Until that instant the archive serves the round's problems with their statements only, and a search in solutions passes them by, while the AI examiner reads the solutions all along. The draft owns it the same way. A hosted round or the pool ignores it, since the archive serves neither.

Figures go to public storage the moment a real import runs, under the problem's slug and a hash of the figure's bytes (`problems/75-csmo-a-iii-1-3f2a9c1b7d4e8a60`). Public storage lists nothing, and the name can't be worked out without the file, so an embargoed round's figures stay out of reach until its texts show them.

## Filling the pool

A draft for `mathcomps-proposals` fills the pool the problem selection picks from. A pool draft is written in English: `language: en`. It carries `visibleSince: 9999-01-01T00:00:00Z`, the instant every round of the pool is held back by, and the import refuses any other (`proposals-embargo`). It names the organization whose pool it fills, `organization: <slug>`, and the import refuses a pool draft naming none or one no organization goes by, and any other draft naming one (`proposals-organization`). Every organization's problems share the pool's round, so a new problem takes a place none of them holds. Each `pN.yaml` carries a `proposal:` block, whose format is in [the draft format reference](../../../web/scripts/PREFLIGHT_README.md#a-problem-of-the-pool).

The import finds a pool problem by its place, the `N` of `pN`, so a pool problem keeps the place it first took. The import refuses a draft that clashes with what the pool holds:

- a new problem with no block (`missing-proposal`), or a block outside the pool (`proposal-outside-pool`);
- a number another problem's proposal in the same organization's pool holds, even one finalized into a round or deleted (`proposal-number-taken`);
- a place holding another organization's proposal (`proposal-other-pool`), a deleted proposal (`proposal-deleted`), another proposal (`proposal-place-taken`), or a problem no proposal files (`proposal-place-unfiled`);
- a category name the pool's organization doesn't list (`proposal-unknown-category`).

The import writes the proposal with its problem. A re-import refreshes its title, area and categories. Setting it aside and deleting it are the reviewers' after that.

## Setup

- **Node + npm** — the preflight runs `web/`'s `draft:preflight` script, so `npm` must be on your PATH with `web/` dependencies installed.
- **Database** — a dry run needs a reachable one as much as a real run does.
- **Cloudflare R2** (real runs only) — uploads need the `CloudflareR2` settings, see [step 6 of the main backend README](../../README.md#6-configure-cloudflare-r2).

Every backend project shares one user-secrets store (see the [main backend README](../../README.md)).
