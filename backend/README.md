# MathComps Backend

The .NET backend for the MathComps application. Includes a Web API and CLI tools for data processing, parsing, and AI-powered features.

## Structure

Source projects live flat under `src/`, named `MathComps.*`:

- **`src/MathComps.Api`** – Main Web API
  - See the [API README](src/MathComps.Api/README.md) for setup and running instructions
- **`src/MathComps.Domain`**, **`src/MathComps.TexParser`** – Domain models and parsing logic
- **`src/MathComps.Infrastructure`** – Persistence (EF Core, migrations) and the services the API and the CLIs share, the defense engine and its prompts among them
  - **`Resources/`** – Shared metadata files (e.g., `metadata.*.json`, `copy.*.json`)
- **`src/MathComps.Shared`**, **`src/MathComps.Shared.Cli`** – Shared utilities and CLI bootstrap
  - **`MathComps.Shared.Cli`** – `CliApp` host bootstrap, `CliRunner`, and `RepoPaths` (lets the CLI tools run from any directory)
- **`src/MathComps.Cli.*`** – CLI tools for data processing (see below)
- **`tests/`** – xunit test projects
- **`scripts/`** – [Tunnel scripts](scripts/README.md) for running the CLIs against staging or production

### Shared Resources

Metadata files in `src/MathComps.Infrastructure/Resources/` are copied to output directories, making them available to both the API and CLI tools at runtime via `ResourcePaths` constants.

### Localization

The API supports multiple languages via the `Accept-Language` HTTP header. The frontend sends this header with each request, and the backend uses it to return localized content.

**How it works:**

- **Request Localization Middleware** (`Program.cs`) – Parses `Accept-Language` header and sets `CurrentCulture`
- **Endpoint Extensions** – Helper methods extract the detected language for service calls

**Key localization files in `Resources/`:**

| File                     | Purpose                                         |
| ------------------------ | ----------------------------------------------- |
| `metadata.shared.json`   | Language-neutral taxonomy structure & order     |
| `metadata.{locale}.json` | Localized names of the archive's competitions   |
| `copy.{locale}.json`     | What the backend writes to people, by feature   |

The competitions the site hosts under `mathcomps` are named by the `competition_texts` table, one row per node and language. A group manifest sets those rows ([Competitions CLI](src/MathComps.Cli.Competitions/README.md)).

**Tags:**

The tag vocabulary lives in the database. `tags` holds each tag's slug and kind, and `tag_texts` its name and description in every language.

**Problem translations:**

Problem statements and solutions are stored in the `problem_texts` table with per-language entries. The original language is marked, and translations are authored as per-language draft content and applied via [bulk-import](src/MathComps.Cli.BulkImport/README.md). The API returns problem text in the requested language, falling back to the original if unavailable.

**Adding a new language:**

1. Create `metadata.{locale}.json` with translated competition/round names
2. Create `copy.{locale}.json` holding every line the other copy files hold
3. Add the locale to the `Language` enum (`src/MathComps.Domain/Localization/Language.cs`)
4. Add a migration for the new value of the `language` Postgres enum, which also inserts the language's `competition_texts` rows for the hosted competitions
5. Author the problem translations for the new locale and apply them via bulk-import
6. The API will automatically serve content based on `Accept-Language`

## Getting Started

### 1. Database Requirements

This application requires **PostgreSQL with the pgvector extension** for AI-powered similarity search features.

#### Quick Setup with Docker

The database runs in Docker while the API runs natively (`dotnet run`). A dedicated
dev-only compose file ([`docker-compose.dev.yml`](docker-compose.dev.yml)) starts just
Postgres (pg16 + pgvector, matching production) with a persistent named volume:

```bash
# From the backend directory
docker compose -f docker-compose.dev.yml up -d
```

The pgvector extension is created automatically by the migrations in step 3, so no
manual `CREATE EXTENSION` is needed. Data persists in the `pgdata_dev` volume across
restarts — use `docker compose -f docker-compose.dev.yml down` to stop, or add `-v` to
wipe the data.

### 2. Configure Database Connection

Set up your database connection string using .NET user secrets:

```bash
# We need a directory with a .csproj
cd backend/src/MathComps.Api

# Set the value of the connection string
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=mathcomps;Username=postgres;Password=postgres"
```

**Remark**: The command above uses the Api project, but the user secrets key is shared for all backend projects (see [`Directory.Build.props`](Directory.Build.props)), so the connection string will be available everywhere.

### 3. Create Database Schema

If creating an empty DB from scratch, apply Entity Framework migrations:

```bash
# From the DB project directory
cd backend/src/MathComps.Infrastructure

# Run the migration tool
dotnet ef database update
```

#### Alternative: Seed from a Production Dump

Instead of building an empty schema with migrations, you can restore a copy of the
production database into the dev container — useful for debugging against real data.

Prod Postgres runs inside a Docker container and only listens on the server's loopback
interface, so you dump it from *inside* the container (where local connections are
trusted — no DB password needed) rather than connecting over the network.

```bash
# 1. On the prod server, from the backend directory, dump the DB to a file.
#    -Fc = compressed custom format (for pg_restore); -T keeps the binary stream clean.
docker compose -f docker-compose.yml -f docker-compose.prod.yml \
  --env-file .env --env-file .env.prod \
  exec -T postgres pg_dump -U mathcomps -Fc mathcomps > prod.dump

# 2. Copy the dump to your machine (adjust the remote path to where prod.dump landed).
scp your-server:~/prod.dump ~/prod.dump

# 3. Restore it into the local dev container (started via docker-compose.dev.yml).
#    Set DB to the target database — keep `mathcomps` to refresh the DB the app connects
#    to, or use another name to keep several dumps side by side.
DB=mathcomps         # the target database name
DUMP=prod.dump       # the local dump file to restore

# Recreate the target DB from scratch, then restore into it. --force terminates any open
# connections (e.g. a running dev backend) so the drop succeeds; --no-owner/--no-acl drop
# the prod-specific `mathcomps` role so it restores as the dev `postgres` user;
# --single-transaction rolls the restore back on errors.
docker compose -f docker-compose.dev.yml exec -T postgres \
  sh -c "dropdb -U postgres --force --if-exists $DB && createdb -U postgres $DB && \
    pg_restore --no-owner --no-acl --single-transaction -U postgres -d $DB" < "$DUMP"
```

The dump's own `CREATE EXTENSION vector` succeeds because both the prod and dev images
ship the pgvector binary, and the restore is clean because both run Postgres 16
(`pg_restore` does not migrate backwards across major versions — another reason the dev
image is pinned to `pg16`). No migration step is needed after a successful restore. Since
these are single-database dumps (the name lives only in the `-d` flag, not the archive),
the same dump file can be restored under any name you choose.

**Creating new migrations:**

When you modify the data model, create a new migration from the Infrastructure directory:

```bash
# From the Infrastructure directory
cd backend/src/MathComps.Infrastructure
dotnet ef migrations add <MigrationName> --startup-project ../MathComps.Api
```

### 4. Configure AI keys (Optional)

The AI-powered tools authenticate with their own keys, each in the relevant project's user secrets:

```bash
# From the backend directory
cd backend

# Embeddings CLI (and anything else using the Gemini embedding API)
dotnet user-secrets set "Gemini:ApiKey" "your-gemini-api-key" --project src/MathComps.Api

# Defense feature (AI examiner) in the API — reaches its models through the configured LLM provider.
# Optional: with "Examiner:UseFake": true the API serves defenses cost-free without a key.
dotnet user-secrets set "Llm:ApiKey" "your-llm-api-key" --project src/MathComps.Api
```

Get your API key from [Google AI Studio](https://aistudio.google.com/app/apikey).

### 5. Configure Clerk Authentication

The API needs three Clerk values for local dev (set once via user secrets — they persist
across runs):

- **Authority** — the Frontend API / issuer URL. Validates incoming JWTs on every
  request; without it the app starts but each request fails with `Clerk authority not found`.
- **Secret key** — used for server-to-Clerk calls (user sync, comment authors, the
  webhook handler).
- **Webhook secret** — `ClerkSettings` validates it whenever its options are loaded,
  which happens on ordinary requests too (not just webhooks) — so it's required to serve
  any request. If you aren't testing real webhooks locally, any non-empty placeholder works.

```bash
# From the API directory
cd backend/src/MathComps.Api

# Use your *development* Clerk instance for local dev
dotnet user-secrets set "Authentication:Clerk:Authority" "https://your-subdomain.clerk.accounts.dev"
dotnet user-secrets set "Clerk:SecretKey" "sk_test_your-clerk-secret-key"
dotnet user-secrets set "Clerk:WebhookSecret" "whsec_placeholder"
```

Find the authority and secret key in the Clerk dashboard under **API Keys** (Frontend
API → authority; Secret keys → secret key) — the same values deployed as
`CLERK_AUTHORITY` and `CLERK_SECRET_KEY`. For the real webhook secret and instructions on
testing webhooks locally, see the [API README](src/MathComps.Api/README.md#webhooks).

### 6. Configure Cloudflare R2

The API reads the AI examiner's problem content from R2's private bucket, the per-handout blobs the
[Handouts CLI](src/MathComps.Cli.Handouts/README.md) publishes. It also stores the files people upload into
comments there and signs the links to them. So the defense, comment and file endpoints need these settings,
and everything else works without them.

```bash
# From the API directory
cd backend/src/MathComps.Api

# The dev bucket's keys. Prod's live in scripts/.env.prod (see scripts/README.md)
dotnet user-secrets set "CloudflareR2:AccountId" "..."
dotnet user-secrets set "CloudflareR2:PublicBucketName" "..."
dotnet user-secrets set "CloudflareR2:PrivateBucketName" "..."
dotnet user-secrets set "CloudflareR2:AccessKeyId" "..."
dotnet user-secrets set "CloudflareR2:SecretAccessKey" "..."
```

Every project shares one user-secrets store, so setting these once also covers the Handouts, Bulk Import
and Grading CLIs, with one key reaching both buckets. The CLIs write handout files and figures to the public
bucket and the examiner's content to the private one; the API reads only the private one. Deployments
pass the API's values as `R2_ACCOUNT_ID` and the `R2_PRIVATE_*` variables in `.env` (see
[Setting up a new server](#setting-up-a-new-server)).

### 7. Set the site's mail address

The API sends its mail from this address, and every response names it in a header. The API refuses to start until it is set.

```bash
# From the API directory
cd backend/src/MathComps.Api

dotnet user-secrets set "Site:ContactAddress" "contact@yourdomain.com"
```

Deployments pass it as `SITE_CONTACT_ADDRESS` in `.env`.

### 8. Run the API

See the [API README](src/MathComps.Api/README.md) for running instructions.

## Development

### Code Formatting

```bash
# From the backend directory
cd backend
dotnet format
```

## CLI Tools

Each tool has its own README.

Every line a command writes is a log line, its report and its crash's stack trace included. Only Spectre's `--help` goes straight to the console. The defaults in `src/MathComps.Shared.Cli/appsettings.logging.json` log our own code from Information and everything else from Warning. Each line reads `12:04:31 info ImportCommand: …`, a multi-line entry repeats that prefix on every line, and a terminal colours the level. A tool's own config files, its user secrets or an environment variable override any of it. A category name holds dots, which the shell won't assign directly, so a one-off run goes through `env`:

```bash
env 'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command=Information' dotnet run --project src/MathComps.Cli.BulkImport -- ./my-draft
```

### Data Pipeline Tools

- **[Bulk Import](src/MathComps.Cli.BulkImport/README.md)** – Dry-runs problem-draft folders against the database, or imports them with `--write`
- **[Competitions](src/MathComps.Cli.Competitions/README.md)** – Declares a hosted group from its manifest: raises the rounds it runs and sets the terms
- **[User Sync](src/MathComps.Cli.UserSync/README.md)** – Syncs every Clerk user into the database
- **[Grading](src/MathComps.Cli.Grading/README.md)** – Lists a group's solutions, exports them for AI pre-grading and uploads the proposals

### AI-Powered Tools

- **[Embeddings CLI](src/MathComps.Cli.Embeddings/README.md)** – Gemini-based vector embedding generator
- **[Similarity System](src/MathComps.Cli.Similarity/README.md)** – Problem similarity calculation using embeddings + tags and other things
- **[Examiner CLI](src/MathComps.Cli.Examiner/README.md)** – AI oral-exam examiner that probes a student's defense of a solution, via the configured LLM provider

### Content Tools

- **[Handouts Parser](src/MathComps.Cli.Handouts/README.md)** – Converts `.tex` handouts to `.json` for frontend

To run any of them against staging or production, go through the [tunnel scripts](scripts/README.md).

## Deployment

The backend supports separate **staging** and **production** environments using Docker Compose override files.

### Everyday commands

```bash
# Start production
./deploy.sh prod up -d

# Start staging
./deploy.sh staging up -d

# Stop staging (saves resources)
./deploy.sh staging down

# View logs
./deploy.sh prod logs -f api
```

### Automatic deploys

Every merge to `main` deploys once the gates are green. The `deploy` job in [ci.yml](../.github/workflows/ci.yml) SSHes to the server and runs [ci-deploy.sh](ci-deploy.sh), which fast-forwards to the commit CI passed, runs `./deploy-prod.sh up -d --build`, and waits for the API's healthcheck. The commands above still work by hand.

Every merge deploys, whatever it touched. One that changed nothing under `backend/` rebuilds from cache and compose keeps the running container, so it costs a minute of CI and no downtime.

The health wait proves the container came up and can reach the database, since `/health` runs a `DbContext` check. That is its whole scope: an LLM backend that is down still passes.

A red `deploy` job is an alert, not a gate. `up -d` swaps the container and applies migrations before the health wait starts, so prod is already serving the new build and failing its healthcheck. Fix forward, or roll back as below.

[deploy.sh](deploy.sh) brings the shared Traefik stack up when no `traefik` container is running. Where it is already up, an edit to [docker-compose.traefik.yml](docker-compose.traefik.yml) reaches the proxy by hand, on the server:

```bash
docker compose -f docker-compose.traefik.yml --env-file .env up -d
```

### Rolling back

To roll back, run `git checkout main && git reset --hard <sha>` on the server, then rebuild. Plain `git checkout <sha>` leaves a detached HEAD, which the next automatic deploy cannot fast-forward, so every later merge fails at that line until someone moves the checkout back onto `main`.

### Setting up a new server

In order. The numbered steps are what any deploy needs, by hand or otherwise; the subsection after them is
what makes deploys automatic.

1. Copy the base example file to `.env`:

   ```bash
   cp .env.example .env
   ```

2. Edit `.env` with your shared values.

3. Create environment-specific overrides:

   ```bash
   cp .env.prod.example .env.prod        # For production
   cp .env.staging.example .env.staging  # For staging
   ```

4. Edit the override files with environment-specific values (`DOMAIN`). Set it in **both**: each file is
   loaded only for its own environment, and a deploy whose file lacks it stops with `DOMAIN: set it in
   .env.<env>`.

5. Create the external volumes once per server. Compose declares them `external: true` and will not create
   them, so a fresh box fails the deploy with `external volume ... not found`:

   ```bash
   docker volume create postgres_data_prod
   docker volume create postgres_data_staging   # only if you run staging
   docker volume create traefik_letsencrypt
   ```

6. Create the per-environment config overrides, empty if you have nothing to override, **before** the first
   `up -d`. Docker turns a missing bind-mount source into an empty directory, which the API then can't read.
   Empty is enough to bring the stack up, but `Cors:Origins` has to follow before the site can call the API. See [Config overrides](#config-overrides) for what goes in them.

   ```bash
   echo '{}' > src/MathComps.Api/appsettings.Production.json
   echo '{}' > src/MathComps.Infrastructure/appsettings.examiner.Production.json
   echo '{}' > src/MathComps.Infrastructure/appsettings.llm.Production.json
   echo '{}' > src/MathComps.Infrastructure/appsettings.photo-reader.Production.json
   ```

7. Deploy by hand once, to check the stack comes up before CI ever touches it:

   ```bash
   ./deploy.sh prod up -d
   ./deploy.sh prod logs -f api
   ```

#### Wiring up automatic deploys

**1. Make the key. On your laptop:**

```bash
ssh-keygen -t ed25519 -f ~/gha-deploy -N "" -C gha-deploy
cat ~/gha-deploy.pub          # copy this line
```

**2. Prepare the server.** SSH in as the deploy user and go to the checkout, wherever it lives:

```bash
cd <your checkout>

# Agent forwarding is blocked in step 3, so an SSH remote stops working. Switch it.
git remote set-url origin https://github.com/PatrikBak/MathComps.git
git checkout main && git pull
```

**3. Install the key. Still on the server, still in that directory.** Paste the public line from step 1 in
place of `ssh-ed25519 AAAA... gha-deploy`:

```bash
mkdir -p ~/.ssh && chmod 700 ~/.ssh
echo "restrict,command=\"$(git rev-parse --show-toplevel)/backend/ci-deploy.sh\" ssh-ed25519 AAAA... gha-deploy" >> ~/.ssh/authorized_keys
chmod 600 ~/.ssh/authorized_keys
```

**4. Back on your laptop, park the server's address in a shell variable**, the same `user@host` you
already SSH to. Steps 5 and 6 use it, and it is what goes in the `PROD_SSH_TARGET` secret in step 7. Type
it once and reuse it, because ssh files a host key under the name you typed: keyscan the IP, hand GitHub
the hostname, and the key it gets back is a different one.

```bash
SERVER=<user>@<host>
```

**5. Check the key works:**

```bash
ssh -i ~/gha-deploy "$SERVER" whoami
```

This runs a real deploy instead of printing a username. That is the forced command doing its job.

**6. Grab the host key:**

```bash
ssh-keyscan -t ed25519 "${SERVER#*@}"
```

Check the fingerprint against the box before you trust it, then keep the output for the next step.

**7. Add the secrets.** In Settings → Environments, create an environment named `production` and set its
deployment branches to `main` only. Add three secrets **to that environment, not to the repo** (this repo is
public):

| Secret | Value |
|---|---|
| `PROD_SSH_KEY` | the whole of `~/gha-deploy`, the file without `.pub` |
| `PROD_SSH_KNOWN_HOSTS` | step 6's output |
| `PROD_SSH_TARGET` | `$SERVER` from step 4, verbatim |

Merge anything to `main` and watch the `Deploy backend` job.

### Reference

#### Database migrations

Migrations are applied automatically on every deploy: a migration bundle (`efbundle`) built into the image (see the [Dockerfile](Dockerfile)) is run by a one-shot `migrate` service against the local Postgres before the API starts.

- The API is gated on the migrate service finishing successfully, so it won't start if a migration fails — the failing migration is named in `./deploy.sh prod logs migrate`, which an automatic deploy dumps into the job log on its way out.
- It's idempotent: a deploy with nothing pending is a no-op.
- Since deploys are automatic, a merged migration reaches the production database with nobody watching. The
  gate on it is the PR, not the deploy.

#### Config overrides

Per-environment `appsettings.{Production|Staging}.json` files, gitignored and bind-mounted over the
baked-in config, so you can change a value without rebuilding the image. Each sits next to the base file it
overrides and only needs the keys it changes. Config binds arrays by index and merges them, so an override changes
or adds entries but never drops the base's extra ones: restate an array in full, and shorten one in the base file.

`.dockerignore` keeps them out of the build context, so the mount is the only copy. Prod secrets never reach
an image layer, and a mount that goes missing leaves the API on the base `appsettings.json`:

- `src/MathComps.Api/appsettings.{Env}.json` → `appsettings.json` (`Cors`, `DefenseLimits`, `RateLimits`, `Examiner:UseFake`, …).
  `Cors:Origins` is the one a server cannot go without: the base file allows `http://localhost:3000` alone, so
  until the override names the site's real origins the browser is refused on every API call while the API itself
  looks healthy. An entry may carry `*` as a wildcard.
  `DefenseLimits` holds the defense feature's caps, a daily spend ceiling in dollars among them, reckoned **per
  user**. See [What the defense ceiling is for](#what-the-defense-ceiling-is-for) for what it does and does not
  reach. Every cap but the ceiling rides to the browser on every session read, so once the API has restarted on the
  new value, the UI follows on the next page load with no frontend deploy.
  `RateLimits` holds how many requests one caller, an IPv4 address or an IPv6 /64, may make in a window. Search
  and the routes a page asks every few seconds have counts of their own, the signed-in one counted per account,
  and the other limited routes share the general one.
- `src/MathComps.Infrastructure/appsettings.examiner.{Env}.json` → `appsettings.examiner.json` (per-step models).
- `src/MathComps.Infrastructure/appsettings.llm.{Env}.json` → `appsettings.llm.json` (LLM endpoint, retries)
- `src/MathComps.Infrastructure/appsettings.photo-reader.{Env}.json` → `appsettings.photo-reader.json` (the photo reader's call and page settings)

- **Apply a change:** edit the file, `./deploy.sh <env> restart api` — no `up -d`, no `--build`. `restart` takes the deploy lock, so it waits if an automatic deploy is in flight.
- **First rollout:** create the files (`echo '{}' > …`) **before** the `up -d` that adds the mounts, else
  Docker turns each missing source into an empty directory. They're gitignored, so `git pull` won't bring them.
- **Locally:** `ASPNETCORE_ENVIRONMENT=Production dotnet run` picks them up too.

#### Error tracking

`Sentry.AspNetCore` ships every `LogError` to Better Stack, which is the route an unhandled exception takes out of [GlobalExceptionHandler](src/MathComps.Api/Extensions/GlobalExceptionHandler.cs). That handler logs each business failure at the level its exception states, so only the ones a bug causes go out. [Program.cs](src/MathComps.Api/Program.cs) drops the SDK middleware's second capture of each. An error names a signed-in caller by Clerk id alone, the id the website's events carry too, and a signed-out one by the SDK's own per-container id. It carries the request body too, when that is JSON under 10,000 bytes. Each error is tagged with its `caller` (`browser`, `website` for the site's own server, `webhook` for Clerk's deliveries, `crawler`, `script`, or `background` outside a request), its route pattern, its language and whether an admin sent it. `#alerts` posts only `browser`, `website`, `webhook` and `background` errors, so a script's or a crawler's is recorded without a ping. `SENTRY_DSN` in `.env` turns it on, and an empty one leaves the SDK disabled.

An error's release is the last commit to touch `backend/`, which [deploy.sh](deploy.sh) reads off the server's checkout. `restart` keeps the release the container was created with, and the next `up -d` stamps the new one.

#### Logging

Each request logs one line as it ends: method, path, status, duration, and the caller's Clerk id when they're signed in. Neither `/health` nor a CORS preflight logs one. Beyond that line, code logs only what it can't tell: a call to an outside service, work no request triggers, and a failure. A database write a request makes gets no line of its own. The API's `appsettings.json` says why each category sits at its level.

#### Where logs go

On the server the API writes one JSON object per log entry to the console, a stack trace included.

The `vector` container reads every container's console output, as configured in [vector.yaml](vector/vector.yaml), which it reloads by itself when a deploy changes it. It writes each container's lines to `/var/log/mathcomps/<date>/<container>.log` on the host, one JSON object per line, so the history outlives every deploy. The `log-cleanup` container deletes the days older than 30.

It also ships the same lines to Better Stack, with the host's disk, memory and CPU, minus the requests from bots probing for `/<anything>/.env`. The source's `BETTER_STACK_SOURCE_TOKEN` and `BETTER_STACK_INGESTING_HOST` in `.env` point it there, and a deploy refuses to start without them. Staging runs neither container of its own, since production's already cover the whole box.

To find today's API errors on the server:

```bash
grep '"level":"error"' "/var/log/mathcomps/$(date -u +%F)/mathcomps-prod-api-1.log"
```

#### Mail

Every mail the API sends waits in `outgoing_mails` until a background loop sends it, and stays there as the record of it. A failed mail is tried again on the schedule in the `MailOutbox` section of `appsettings.json`. Students and graders are mailed about new messages in grade conversations, one mail per person once a quiet while passes with nothing new for them, and never two in quick succession, timed by the `GradeMessageMail` section. A student is mailed their total once every problem they wrote about in a round is final, queued by the grading write that finalizes the last one. Mail goes out from `Site:ContactAddress` (`SITE_CONTACT_ADDRESS` on a server), through Resend wherever `RESEND_API_KEY` is set. On the server only `.env.prod` sets the key. Without a key every mail goes to the log, so an API running on a copy of prod data mails nobody. To try Resend for real outside prod, set the key with a redirect, and the API refuses to start outside Production with a key alone:

```bash
# On your machine, from backend/src/MathComps.Api
dotnet user-secrets set "Mail:ResendApiKey" "re_..."
dotnet user-secrets set "Mail:RedirectTo" "delivered@resend.dev"
```

`delivered@resend.dev` is Resend's own test inbox, and a real inbox of yours works the same way. Every send counts against the daily cap. Resend's free plan allows 100 mails a day across Clerk's login mails too, and a mail over the cap waits for the next UTC day.

#### What the defense ceiling is for

It guards against an honest user running away with the bill. It bounds one account, and sign-up is free, so a determined user opens another.

A turn or photo reading made while the student is competing skips it: from their clock starting to the earlier of the hand-in and the clock running out. Everything else counts: the same problems after the competition, a forfeited entry, which ran no clock, and a practice run, whose group never closes. Skipped work writes `defense_spends` rows with `counts_against_ceiling = false`, which is what to sum if it ever starts to matter.

#### What `deploy.sh` does around compose

`up`, `down` and `restart` take `/tmp/mathcomps-deploy-<env>.lock`, so a hand deploy and an automatic one can't interleave. Whoever gets there second blocks until the first finishes: your terminal sits there while CI deploys, and CI's job sits there while you do. It gives up after 25 minutes. `logs`, `ps` and `exec` don't take the lock.

After an `up`, success or failure, the script reclaims what the `--build` left behind: images older than 24 hours, and the build cache above 10 GB. It then exits with compose's status, not the prune's.

The `==>` status lines go to stderr, so `$(./deploy-prod.sh ps -q api)` returns just the container id.
