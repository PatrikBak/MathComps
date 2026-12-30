# Grading CLI

Reads a Mathilding group out of the database for AI pre-grading, and uploads what the AI graders propose. Only `upload --write` changes the database.

## How It Works

1. A solution is one student's entry and one problem they started a conversation about while the entry's clock ran. A preparer's run is nobody's to grade, so it never shows.
2. `status` says how far each solution has got.
3. `export` writes the finished ones out, one file per problem, with nothing a grader wrote: no marks, comments, claims or notes. Whoever reads the files grades without having seen anybody's grade.
4. `upload` checks the AI graders' results and puts them where the people grading see them. A proposal is never a grade.

## Command Reference

### status

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- status mc-2026-5
```

Per problem, a count of its solutions in each state, with how many have a proposal, then one line per solution: state, entry id, username, and whether it has a proposal. The states are `running` (the clock is still going), `finished` (no mark yet), `marked` (a grader gave a mark) and `final`. No mark is printed.

Exits `0`, or `1` when no graded group goes by the slug.

### export

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- export mc-2026-5 plans/pre-grading/mc-2026-5
```

Writes `<folder>/problems/<slug>.json`, replacing what an earlier export left. A solution whose clock still runs is left out, and the run says how many were. Export a few minutes after the last clock stops: a message is saved together with Mathilda's reply to it, so one sent at the very end can still be on its way.

```json
{
  "problem": "76-mathcomps-elementary-december-1",
  "texts": [{ "type": "Statement", "language": "SK", "isOriginal": true, "text": "..." }],
  "solutions": [
    {
      "entryId": "...",
      "student": "username",
      "selfAssessment": "...",
      "conversations": [
        {
          "number": 2,
          "messages": [{ "number": 0, "role": "Examiner", "text": "...", "photoTexts": [], "drawings": 0 }]
        }
      ]
    }
  ]
}
```

- `texts` holds every text of the problem. The types are `Statement`, `Solution`, `Hints` and `GradingNote`.
- A conversation's `number` is the one the grading dialog shows. Conversations that don't count are left out, so numbers can have gaps.
- A message's `number` is its place in the conversation, from 0. Messages sent after the clock are left out.
- `role` is `Candidate` for the student and `Examiner` for Mathilda.
- `text` is what was sent, a photographed page's text included. `photoTexts` is what was read off each page, before the student edited it, one entry per photo.
- `drawings` counts the drawings on a message's photos. The drawings themselves aren't exported.
- `selfAssessment` is what the student wrote about their own solution for the grader. It is absent when they wrote nothing.
- `student` is absent for a deleted account.

Exits `0`, or `1` when no graded group goes by the slug.

### upload

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- upload mc-2026-5 plans/pre-grading/mc-2026-5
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
npm --prefix web run pre-grading:validate -- plans/pre-grading/mc-2026-5/results/76-mathcomps-elementary-december-1.json
```

## Setup

**Database**: set the connection string in user secrets (see the [main backend README](../../README.md)).

**Against prod**, from the repository root:

```bash
backend/scripts/invoke-tool.sh grading export mc-2026-5 plans/pre-grading/mc-2026-5
```
