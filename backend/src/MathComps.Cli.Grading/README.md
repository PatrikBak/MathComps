# Grading CLI

Reads a Mathilding group out of the database for AI pre-grading. It only reads.

## How It Works

1. A solution is one student's entry and one problem they started a conversation about while the entry's clock ran. A preparer's run is nobody's to grade, so it never shows.
2. `status` says how far each solution has got.
3. `export` writes the finished ones out, one file per problem, with nothing a grader wrote: no marks, comments, claims or notes. Whoever reads the files grades without having seen anybody's grade.

## Command Reference

### status

```bash
dotnet run --project backend/src/MathComps.Cli.Grading -- status mc-2026-5
```

Per problem, a count of its solutions in each state, then one line per solution: state, entry id, username. The states are `running` (the clock is still going), `finished` (no mark yet), `marked` (a grader gave a mark) and `final`. No mark is printed.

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

## Setup

**Database**: set the connection string in user secrets (see the [main backend README](../../README.md)).

**Against prod**, from the repository root:

```bash
backend/scripts/invoke-tool.sh grading export mc-2026-5 plans/pre-grading/mc-2026-5
```
