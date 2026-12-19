# Competitions CLI

Declares a hosted group: the batch of rounds the site runs itself as one competition, and the terms it runs on. A single-command tool: pass it the group manifest, no subcommand.

It imports no problems. It does raise the rows a competition needs to exist: the taxonomy nodes its path names, the season, and the round itself, each created only if the database has not met it yet. It stores what each node is called, in every language. Then it sets the window, the clock, the size and whether the group takes re-entries. The problems land later, through the [Bulk Import CLI](../MathComps.Cli.BulkImport/README.md), onto the rounds this tool raised.

So a month goes on the site the day its dates are decided, months before anybody picks what it will ask.

## Usage

```bash
dotnet run --project backend/src/MathComps.Cli.Competitions -- ./data/problems/mc-2026-1.group.json
dotnet run --project backend/src/MathComps.Cli.Competitions -- ./data/problems/mc-2026-1.group.json --write
```

A plain run makes every check and reports what would happen, writing nothing. `--write` declares the group. There's no separate `validate` command: every refusal fires before the run commits either way, so the dry run is the whole check.

Exits `0` when the group is declared (or would be), `1` on anything else: a refused manifest, a manifest that will not parse, or no file at the path given.

## The manifest

```json
{
  "slug": "mc-2026-6",
  "opensAt": "2026-12-28T00:00:00+01:00",
  "closesAt": "2027-01-11T23:59:59+01:00",
  "clockMinutes": 240,
  "allowsReentry": false,
  "problemCount": 4,
  "rounds": [
    {
      "competitionPath": "mathcomps-special-county_a",
      "seasonYear": 2026,
      "names": {
        "sk": {
          "shortName": "Príprava na krajské A",
          "fullName": "Príprava na krajské A",
          "urlSlug": "priprava-krajske-a",
          "description": "Krajské kolo MO kategórie A nanečisto."
        },
        "cs": { "shortName": "...", "fullName": "...", "urlSlug": "...", "description": "..." },
        "en": { "shortName": "...", "fullName": "...", "urlSlug": "...", "description": "..." }
      }
    }
  ]
}
```

Leave `closesAt` out for a group that never closes, the way `mc-practice.group.json` does.

`problemCount` is how many problems each of the group's competitions asks. It is announced rather than counted, because a group goes on the site the day its dates are set and the problems are picked later. Every round the manifest names then holds either nothing yet or exactly that many, and a student is refused an entry into one still short of it.

The slug is what the group is addressed by, so re-running the manifest updates the same group, and a round the manifest no longer names is released. That freedom lasts until somebody enters: from the first entry on, the window, the clock, the re-entry rule and the size can no longer change, and a round that has been entered can no longer be dropped. Everything else stays editable, and re-running an unchanged manifest is fine. Once a selection board is finalized into the group, the group can't be declared again at all.

A group carries no name of its own. Its rounds hang off competition nodes the manifest names, and the heading is read off whichever of them sorts first in the taxonomy. Nothing checks that the rest agree, so giving every category of a group the same name is on you.

### Names

`names` says what each language calls the round's node, and every language has to be there. Declaring again sets them as written, so a correction is an edit and a re-run.

- `shortName` and `fullName` are what the node is shown as. A node standing alone, outside the category nodes, is the group's whole heading, so its name has to read on its own: "Príprava na školské A", never just "A". A name has to hold for every year the node runs, so `September` and never `September 2026`.
- `urlSlug` is what the competition is addressed by, in that language: lowercase ASCII words joined by `-`. `pokrocila-september` in Slovak reaches `/sk/mathildovanie/pokrocila-september-2026`, the season's start year being appended to it. A node may give the same one in two languages, but no two nodes may share one.
- `description` is a sentence or two, shown under the group's terms, saying what the competition is. A competition under `mathcomps-special` has to carry one in every language. Any other node carries one in every language or in none.

## Declaring a group

Run this tool with the group manifest. It raises whatever the manifest names that is not there.

The path says where the node sits. A group is whatever the program runs as one batch. One run at every level gets one `mathcomps-<category>-<month>` node per category, like `mathcomps-elementary-september`, `mathcomps-intermediate-september` and `mathcomps-advanced-september`. The level is what tells a group's competitions apart, so a group of one competition needs none: its node sits outside the category nodes. The practice one is `mathcomps-practice`, and every other sits under `mathcomps-special`, like `mathcomps-special-school_a`. A node under a category or under `mathcomps-special` takes the slot after the last one there, so no code changes for a new competition. A slug joins its words with `_`, since `-` is what joins a node to its parent. A path under a category or under `mathcomps-special` that the taxonomy has not met is registered as a new node, so a typo makes a node of its own. The run names every node it registers, so read those lines on the dry run.

The problems are their own job, whenever they are ready: one bulk-import draft per round, naming the same node. Re-run this tool afterwards to check what landed matches what the group announced.

## What it refuses

The whole run sits in one transaction, and every refusal fires before it commits, so a manifest is carried out whole or not at all. That covers the rows raising a node writes on its way down, which land mid-walk and are rolled back with everything else.

The document on its own, before the database is opened at all:

- A manifest carrying no `slug`, no `opensAt`, or a `clockMinutes` or `problemCount` that isn't positive. A field the JSON never named arrives as a blank rather than as a complaint, so each of these is checked by hand.
- A `closesAt` at or before `opensAt`.
- A manifest naming no rounds, or an entry in `rounds` carrying no `competitionPath` or no `seasonYear`.
- A round whose `names` leave a language out, leave a `shortName`, `fullName` or `urlSlug` blank, give a `urlSlug` no URL can carry, or leave a description out where one is needed. Two rounds of the manifest wanting the same `urlSlug` are refused too.
- A round outside the `mathcomps` root, which would have the group claiming rounds of a competition the site only carries.
- A round of a group of several at no level, or at one another round runs at too, since nothing would tell it apart from the others.

Then against what has actually landed:

- A competition path the taxonomy cannot place a round on: one that does not sit directly under `mathcomps-special` or a category node, or one the taxonomy gives competitions below it, which is a container rather than a sitting. A container is a code change, so it is not the tool's to invent; every other row on the path it raises itself.
- A `urlSlug` another node already has, in any language.
- A round holding problems whose `visibleSince` disagrees with `closesAt`. The embargo is what actually holds the problems back, so a group promising a closing date its rounds don't keep is refused. A round still holding nothing carries the embargo this tool wrote for it, and a corrected manifest moves it. A group with no `closesAt` promises no date at all, so its rounds may carry any `visibleSince` — a date far enough out keeps a practice group's problems unpublished for good.
- A round holding a problem without a statement or a solution in one of the site's languages. Nothing downstream has a fallback for a language a problem was never written in.
- A round holding problems, but not the `problemCount` the manifest announces. A round holding nothing yet passes: that is the case this tool exists for. The card promises that number to everybody who reads it, and every level of a group runs the same paper, so a draft that landed short has to be fixed rather than announced around.
- A round another group already claims, since a round belongs to one group and moving it would silently start reading its clock off the group it landed in.

And the group as it already stands:

- A manifest changing the window, the clock, the re-entry rule or the size of a group somebody has already entered. An entry was spent on the terms that stood when it was spent.
- A manifest dropping a round somebody has already entered. A round the manifest no longer names is released, and a released round's problems are closed to everybody, so dropping an entered one takes back what the entry bought.
- Any manifest for a group a selection board was finalized into, an unchanged one included. The board reads its papers off the group's rounds.

## Setup

**Database** — set the connection string in user secrets (see the [main backend README](../../README.md)). Every check reads what has actually landed, so a reachable DB is required even for a dry run.
