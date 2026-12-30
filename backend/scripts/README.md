# Scripts

Convenience scripts for working with the staging and production databases locally via an SSH tunnel. The remote Postgres only listens on the box's loopback, so every command reaches it through a tunnel.

The tools these run live under [`backend/src/MathComps.Cli.*`](../README.md#cli-tools); the draft importer is the [Bulk Import CLI](../src/MathComps.Cli.BulkImport/README.md).

## Setup

1. Copy `.env.example` to `.env` and fill in your SSH credentials:

   ```bash
   cp .env.example .env
   ```

2. Edit `.env` with your actual values. `SSH_HOST` should be a host alias from `~/.ssh/config` (which supplies the user, hostname and key), so no key path is needed here.

3. Create `.env.prod` for the R2 keys a prod publish or a prod grading export uses, the `CloudflareR2__*` lines listed in `.env.prod.example`. `.env.prod` / `.env.staging` also override any other secret that differs between environments (e.g. a different DB password for staging):

   ```bash
   cp .env.prod.example .env.prod
   ```

   The per-environment ports already ship in the committed `.env.prod.example` / `.env.staging.example`, so you don't need these files just to switch environments.

## Usage

### Running tools

`invoke-tool.sh` handles the tunnel for you — one command, no separate tunnel step. It reuses an already-open tunnel if one is listening (see below), otherwise opens its own and closes it on exit:

```bash
# Run a tool against the production database (prod is the default environment)
./invoke-tool.sh sync-users

# Run against staging instead
./invoke-tool.sh -e staging sync-users

# Use a specific launch profile
./invoke-tool.sh embeddings -p "Regenerate"

# Check problem drafts against the database, or import them with --write (one or more folders; globs allowed)
./invoke-tool.sh -e staging bulk-import ./my-draft # every check, keeps nothing
./invoke-tool.sh -e staging bulk-import 'data/problems/skmo-*' # a whole batch
./invoke-tool.sh -e prod bulk-import ./my-draft --write # the real import
```

On prod, `bulk-import` gets `--publish`, so its figures go to prod's R2 bucket with the keys in `.env.prod`.

Relative paths (like `./my-draft`) resolve against your current directory, not the tool's project directory.

Run `./invoke-tool.sh` with no arguments for the current list of commands.

### Opening a standalone tunnel

When you want a long-lived tunnel — e.g. for a database GUI — open one directly and leave it running:

```bash
# Production (default)
./open-db-tunnel.sh

# Staging
./open-db-tunnel.sh staging
```

The database is then reachable at `localhost:$DB_TUNNEL_PORT`. Press Ctrl-C to close the tunnel.

## Environment loading order

The scripts load environment variables in this order (later files override earlier):

1. `.env.example` — base defaults
2. `.env.{prod|staging}.example` — env-specific defaults (ports)
3. `.env` — your secrets (SSH host alias, passwords)
4. `.env.{prod|staging}` — env-specific secret overrides (e.g. a different password per environment)

## Scripts

- **`open-db-tunnel.sh`** – Opens an SSH tunnel to the database and holds it open.
- **`invoke-tool.sh`** – Runs a CLI tool against the tunneled database (auto-manages its own tunnel).
- **`psql.sh`** – Opens an interactive `psql` on the tunneled database (`./psql.sh [prod|staging]`, prod by default). Autocommit is off, so nothing lands until `COMMIT;`.
- **`lib-env.sh`**, **`lib-tunnel.sh`** – Shared helpers the scripts source: `lib-env.sh` loads the environment, `lib-tunnel.sh` opens the tunnel or reuses an open one.
- **`publish-handouts.sh`** – Publishes the handouts to prod's R2 bucket once their PR has merged. It refuses unless the checkout is at `origin/main` with nothing uncommitted.
