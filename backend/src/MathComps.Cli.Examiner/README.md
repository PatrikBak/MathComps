# Examiner CLI

Runs Mathilda, the AI examiner who probes a student's defense of an olympiad solution. Given a fixture folder holding the conversation so far, it writes the next examiner reply and appends it to the transcript. Its `read-photo` command reads photos of handwritten pages.

The engine lives in `MathComps.Infrastructure` (`Services/Defense`). Two drivers share it: this CLI, which reads fixture files, and the API, which persists real defense conversations. The model is reached through an OpenAI-compatible provider via `Microsoft.Extensions.AI`. This CLI works entirely from files on disk and spends whatever you ask it to, since the `DefenseLimits` caps apply to the API alone.

## How It Works

One turn is a loop, not one call.

1. **Generate** writes the reply.
2. **Math-check** verifies every claim in it against the reference. It also says whether the candidate's solution is complete yet and whether the reply ends the conversation. An ending while a step is still owed goes back as an early close, and a solution on which the check lists nothing owed counts as complete. A reply that keeps asking on a solution the check calls complete ships as drafted.
3. **Leak-check** looks for a step handed over unearned.
4. **Language-check** says whether the reply drifted out of the language the candidate wrote in, and whether a word in it takes the candidate for a man or a woman.
5. **Route-check** says whether the question left the candidate's own work to ask for a reference step.

The guards run concurrently on every reply. When one flags it, the reply is regenerated with that flaw named and checked again, up to `Examiner.MaxRevisions` times. Each retry first sees every earlier draft of the turn with every check's verdict on it.

What ships when the cap runs out depends on the flag. A wrong claim, a leak or an early close gets a constrained holding reply in place of the flagged draft, and that reply ships whatever the checks say of it. A language switch, a guessed gender or a route takeover ships the last draft as it stands, so its challenge still carries the exam forward.

### Per-step models

Each step sets its own `Model`, `FallbackModels`, `ReasoningEffort` and `MaxOutputTokens` in `appsettings.examiner.json`, so you tune one without touching the others. `MaxOutputTokens` bounds a runaway generation, and on a budget-based thinking model it also caps how deep the step thinks.

Every step runs at `medium` effort except the math check, which runs a stronger model at `low`. A higher effort makes a step slower, and a turn waits for its slowest check.

`FallbackModels` is the chain the provider walks when the primary never answers, which is the one failure the retry cannot cover. Make every hop a different host that takes a JSON schema and a system message. Google's own API and Vertex count as one host, since both are Google's. Two hops on one host go down together, and a model the provider will not carry a system message to answers with the persona missing and calls it a success.

### Output

Each turn prints the reply, every guard's verdict, the revision count, and the turn's cost, priced from what the provider billed each call.

Above that sits the breakdown the total can't give you: one line per call naming the step, its model and reasoning level, what it billed, how many output tokens were thinking, and how long it took. A revised turn also prints each rejected draft with the verdicts that sank it. The guards judge at the same time, so their durations overlap rather than adding up. `check` prints the same call lines and verdicts for the one reply it judges, and what the checks cost.

## Usage

```bash
# Write the next examiner reply into the fixture's transcript.
dotnet run --project backend/src/MathComps.Cli.Examiner -- data/defense-fixtures/example

# Judge the transcript's last examiner reply with every check, generating nothing.
dotnet run --project backend/src/MathComps.Cli.Examiner -- check data/defense-fixtures/example

# Rewind the transcript to its opening candidate turn.
dotnet run --project backend/src/MathComps.Cli.Examiner -- strip data/defense-fixtures/example

# Rewind to the third candidate turn instead.
dotnet run --project backend/src/MathComps.Cli.Examiner -- strip data/defense-fixtures/example --keep 3

# Read photos of handwritten pages into their text and figure crops.
dotnet run --project backend/src/MathComps.Cli.Examiner -- read-photo ~/photos/*.jpg
```

The transcript's last turn must be a `## Candidate` turn, since the examiner replies to the candidate.

`check` takes the opposite: its transcript ends on the `## Examiner` reply to judge, and the turns before it are what that reply answers. It writes nothing back, so a check's prompt or model can be tried on replies already on record, the same reply every run.

**`strip` options:**

- `--keep <COUNT>`: how many `## Candidate` turns to keep; the transcript ends with that turn (default: 1)

A mid-conversation rewind keeps the examiner turns written before any prompt change. That is what you want for "the conversation was fine through turn N, regenerate from there", and it is not a clean comparison of new prompts.

`read-photo` runs the photo reader (`Services/Photos`) on local files. Each photo's reading goes to a `<name>-reading` folder beside it: the text as `text.md`, the page the model read as `page.jpg`, and each drawing as a JPEG named after its label (`Figure 2` is `figure-2.jpg`), replacing what an earlier run wrote. It prints each photo's figure count, the model that answered, the cost and the time, then what the run spent. The prompt is [`Prompts/read-photo.txt`](../MathComps.Infrastructure/Prompts/read-photo.txt), sent as the user message beside the page. To try another model or prompt, override the config from the environment:

```bash
PhotoReader__Reading__Model=google/gemini-4-hydrogen PhotoReader__Reading__Prompt=/abs/path/prompt.txt \
  dotnet run --project backend/src/MathComps.Cli.Examiner -- read-photo ~/photos/*.jpg
```

A photo the API couldn't read is kept in the private bucket as it was uploaded, under the `defense/photos/failed/<user id>/<id>` key its log line names. Download it from there to read it again here.

**`read-photo` options:**

- `--parallel <COUNT>`: how many photos are read at once (default: 3)

## Fixtures

A fixture is a folder holding three files:

- `problem.md`: the problem statement, seen by both sides
- `reference.md`: the reference solution, in the examiner's context only
- `transcript.md`: the conversation, alternating `## Candidate` and `## Examiner` blocks

A `## Candidate` block can carry the drawings a photo of the candidate's page was cut into, one line each, with the JPEG's path relative to the fixture folder:

```markdown
## Candidate

The bisectors meet at $I$, see the picture.

![Figure 1](crops/figure-1.jpg)
```

Loading takes those lines out of the turn's text and hands the examiner the drawings beside it, in the order the lines are written. What the brackets hold is never read. A missing file or one that isn't a JPEG stops the load with the file's name. Writing the next reply back into `transcript.md` keeps the lines.

The flaw planted in the candidate's solution lives only in the generator's brief while it plays the candidate, so the examiner has to find it from the reasoning.

Working fixtures live under `data/defense-fixtures/` (gitignored). The committed one is [`Fixtures/example/`](../../tests/MathComps.Cli.Examiner.Tests/Fixtures/example) in the test project. It holds an opening `## Candidate` turn and nothing else, so it anchors the format rather than showing a conversation worth judging.

### Skills

Two Claude Code skills wrap the CLI:

- **`generate-conversation`**: writes a new fixture and drives a whole conversation, playing the candidate against this CLI turn by turn
- **`judge`**: reads a finished transcript and grades the examiner, one blind reviewer per dimension, then proposes prompt fixes

Generate, judge, edit the files under `Prompts/`, generate again. Every pass is a fresh conversation: the candidate's turns depend on the examiner's, so nothing replays from a frozen script.

## Setup

The provider's API key goes in user secrets:

```bash
# From the Examiner CLI directory
cd backend/src/MathComps.Cli.Examiner

dotnet user-secrets set "Llm:ApiKey" "your-api-key-here"
```

Every backend project shares one user-secrets store (see the [main backend README](../../README.md)).

The config files are required at startup: [`appsettings.examiner.json`](../MathComps.Infrastructure/appsettings.examiner.json) for the examiner's steps, [`appsettings.photo-reader.json`](../MathComps.Infrastructure/appsettings.photo-reader.json) for the photo reader, [`appsettings.llm.json`](../MathComps.Infrastructure/appsettings.llm.json) for the endpoint.

## Prompts

The examiner has one template per step in [`Prompts/`](../MathComps.Infrastructure/Prompts): `generate.txt`, `math-check.txt`, `leak-check.txt`, `language-check.txt` and `route-check.txt`. Each is that step's system message.

The user message is the conversation so far, each drawing right after the text of the turn it came with, numbered from 1 in each turn (`Their drawing 1:`). The math-, leak- and route-checks get the proposed reply appended to it. The language check gets the candidate's latest turn and the proposed reply as text, and nothing else.

[`Prompts/Notes/`](../MathComps.Infrastructure/Prompts/Notes) holds the shorter pieces that fill the generate prompt: one instruction per flaw a guard can raise, the wrapper that marks them to the examiner as a revision, the wording a retry shows the turn's earlier drafts and every check's verdict on each in, the holding note a draft that outlasted the cap is replaced with, and the guidance for a reference carrying an `## AUTHOR'S HINTS` section.

`turn-so-far.txt` is the one note split into sections, each opened by its name in square brackets on a line of its own. The engine reads a fixed set of them and refuses a file with one missing, unknown or written twice.

Every template and note has its own config key, so a run can swap one: `Examiner__Notes__Leak=/abs/path/note.txt` does for a note what `Examiner__Generate__Prompt` does for a whole template. Both take `{token}` holes. A note carrying a token nothing fills, or missing one it needs, is refused when the turn reads it, while an unknown token in a template reaches the model as written.
