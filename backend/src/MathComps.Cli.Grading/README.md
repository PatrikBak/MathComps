# Grading CLI

Reads a Mathilding group out of the database for AI pre-grading, handles the files of a grading run, and uploads what the AI graders propose. Only `upload --write` changes the database.

## How It Works

1. A solution is one student's entry and one problem they started a conversation about while the entry's clock ran. A preparer's run is nobody's to grade, so it never shows.
2. `status` says how far each solution has got.
3. `export` writes the finished ones out, one file per problem, with nothing a grader wrote: no marks, comments or notes, only whether one has touched a solution. Whoever reads the files grades without having seen anybody's grade.
4. `prepare` writes what the AI graders open, with each solution under a code instead of its student's name, and prints the input of the pre-grading workflow (`.claude/workflows/pre-grade.js`), which Claude Code runs.
5. `collect` turns the finished run into results, and `audit` checks that its agents only read inside `reading/`.
6. `upload` checks the results and puts them where the people grading see them. A proposal is never a grade.

A run has a folder of its own, such as `plans/pre-grading/mc-2026-5/2026-12-30`:

| Subfolder | What it holds | Written by |
| --- | --- | --- |
| `problems/` | texts, conversations, usernames | `export` |
| `photos/` | the pages students photographed | `export` |
| `reading/` | what the agents open, no usernames | `prepare` |
| `results/` | what gets uploaded | `collect` |
| `review/` | how each mark came about | `collect` |

## Command Reference

### status

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- status mc-2026-5
```

Per problem, a count of its solutions in each state, with how many have a proposal, then one line per solution: state, entry id, username, and whether it has a proposal. The states are `running` (the clock is still going), `finished` (no mark yet), `marked` (a grader gave a mark) and `final`. No mark is printed.

Exits `0`, or `1` when no graded group goes by the slug.

### export

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- export mc-2026-5 plans/pre-grading/mc-2026-5/2026-12-30
```

Writes `<folder>/problems/<slug>.json` and `<folder>/photos/`, replacing what an earlier export left. A solution whose clock still runs is left out, and the run says how many were. Export a few minutes after the last clock stops: a message is saved together with Mathilda's reply to it, so one sent at the very end can still be on its way.

```json
{
  "problem": "76-mathcomps-elementary-december-1",
  "texts": [{ "type": "Statement", "language": "SK", "isOriginal": true, "text": "..." }],
  "scheme": { "text": "...", "since": "2026-12-30T02:10:00+00:00" },
  "solutions": [
    {
      "entryId": "...",
      "student": "username",
      "selfAssessment": "...",
      "conversations": [
        {
          "number": 2,
          "messages": [
            {
              "number": 0,
              "role": "Examiner",
              "text": "...",
              "photoTexts": [],
              "photos": [],
              "drawings": 0,
              "isHintClick": false
            }
          ]
        }
      ],
      "touched": false,
      "suggestion": { "feedbackIdeas": "..." }
    }
  ]
}
```

- `texts` holds every text of the problem. The types are `Statement`, `Solution`, `Hints` and `GradingNote`.
- `scheme` is the marking scheme of the newest run, and `since` is when the problem began to stand under that text. It is absent before the first upload.
- A conversation's `number` is the one the grading dialog shows. Conversations that don't count are left out, so numbers can have gaps.
- A message's `number` is its place in the conversation, from 0. Messages sent after the clock are left out.
- `role` is `Candidate` for the student and `Examiner` for Mathilda.
- `text` is what was sent, a photographed page's text included. `photoTexts` is what was read off each page, before the student edited it, one entry per photo.
- `photos` names the message's pages under `photos/`, in order.
- `drawings` counts the drawings on a message's photos. The drawings themselves aren't exported.
- `isHintClick` says the student sent the message with the hint button.
- `suggestion` is what the AI suggests telling the student, with no mark. It is absent until a run proposes something for the solution, and its `feedbackIdeas` is null where there is nothing to tell.
- `touched` says whether a grader has taken the solution or given it a mark.
- `selfAssessment` is what the student wrote about their own solution for the grader. It is absent when they wrote nothing.
- `student` is absent for a deleted account.

Pages come from the private R2 bucket (see [Setup](#setup)). A page the bucket lacks is named, left out of `photos`, and the rest is written.

Exits `0`, or `1` when no graded group goes by the slug, a page couldn't be fetched or a setting for the bucket is missing.

### prepare

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- prepare plans/pre-grading/mc-2026-5/2026-12-30
```

Writes `<folder>/reading/` and prints one line of JSON to start the workflow with. Problem slugs after the folder limit the run. Every solution with no suggestion is marked. One with a suggestion is marked again only when the scheme changes and no grader has touched it.

It refuses while a file that decides how a run works differs from the last commit: `.claude/agents/pre-grade*`, `.claude/workflows/pre-grade*` or this tool. `--trial` runs anyway, and `upload` refuses what such a run saves.

### collect

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- collect plans/pre-grading/mc-2026-5/2026-12-30 wf_...
```

Reads the finished run from Claude Code's files under `~/.claude/projects`, writes `results/` and `review/`, then does what `check` does. It writes nothing unless every problem of the run can be put together, and it never writes over results on disk which say something else.

### check

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- check plans/pre-grading/mc-2026-5/2026-12-30
```

Checks `results/` against `problems/` without the database, as after an edit by hand. Problem slugs after the folder limit it. It refuses whatever `upload` would refuse that the files can show, bar a trial run's commit, and also a mark under 6 that names nothing missing, a text naming a message by its number or a solution by its code, and a marked solution with no proposal.

### audit

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- audit plans/pre-grading/mc-2026-5/2026-12-30 wf_...
```

Names the models the run's agents ran on, and every call which did anything but read inside `reading/`. Exits `1` when there is one, or when no transcript shows a call.

### upload

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- upload mc-2026-5 plans/pre-grading/mc-2026-5/2026-12-30
```

Reads `<folder>/results/<slug>.json`, one file per problem, or only the problems whose slugs follow the folder. A plain run is a dry run: it makes every check and write and keeps nothing. `--write` uploads.

```json
{
  "problem": "76-mathcomps-elementary-december-1",
  "gitCommit": "<the full 40 hex digits>",
  "finishedAt": "2026-12-29T02:10:00+01:00",
  "scheme": "...",
  "proposals": [
    {
      "entryId": "...",
      "summary": "...",
      "needsDecision": "Could be 3, if you accept the last step.",
      "theirWork": [{ "points": 2, "text": "...", "messages": [{ "conversation": 1, "message": 19 }] }],
      "help": [{ "points": 1, "text": "...", "messages": [{ "conversation": 1, "message": 16 }] }],
      "missing": [{ "text": "...", "messages": [{ "conversation": 1, "message": 17 }] }],
      "feedbackIdeas": "...",
      "remarks": [{ "message": { "conversation": 1, "message": 16 }, "category": "GaveAway", "text": "..." }]
    }
  ]
}
```

`conversation` and `message` are the numbers `export` writes. A proposal's suggested mark is the points of `theirWork` and `help` together. A remark's `category` is a `DefenseReportCategory`.

An upload adds a run to the problem, in one transaction, and earlier runs stay. A solution a grader holds a claim on or has ever marked keeps the suggestion it has, and the report names it as kept. A file with anything wrong changes nothing and says what is wrong, and the other files still go. Refused:

- points adding up past 6, or a line worth less than 1;
- a line with no text or no message, or a message that doesn't exist or doesn't count;
- a remark that isn't on one of Mathilda's replies, is filed as praise or names no known category;
- an entry that holds no finished solution of the problem, or two proposals for one;
- a text the site can't render, such as broken math;
- results the problem has already, told by their `finishedAt`;
- any blank text (leave `needsDecision` and `feedbackIdeas` out or null), a commit that isn't the full 40 hex digits, a missing, unknown or repeated JSON property, a file not named by its problem, a problem the group doesn't have.

Exits `0` when every file was taken, and `1` otherwise.

The rendering check is the web app's, so `upload` needs `npm install` done in `web/`. It runs on a results file alone too, without the database:

```bash
npm --prefix web run pre-grading:validate -- plans/pre-grading/mc-2026-5/2026-12-30/results/76-mathcomps-elementary-december-1.json
```

## Setup

**Database**: set the connection string in user secrets (see the [main backend README](../../README.md)).

**Photos**: once there is a page to fetch, `export` needs `AccountId`, `AccessKeyId`, `SecretAccessKey` and `PrivateBucketName` of `CloudflareR2`. Dev's go into user secrets. Prod's go into `backend/scripts/.env.prod` as `CloudflareR2__AccountId` and so on.

**Against prod**, from the repository root:

```bash
backend/scripts/invoke-tool.sh grading export mc-2026-5 plans/pre-grading/mc-2026-5/2026-12-30
```
