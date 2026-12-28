/**
 * Says which texts of a pre-grading results file the site can't render.
 *
 * Run with:
 *   npm run pre-grading:validate -- <results.json> [--json]
 *
 * `--json` writes the findings to stdout as a JSON list (the machine contract); the default prints them
 * for a person. The process exits 0 when every text renders and 1 otherwise.
 */

import fs from 'fs'
import path from 'path'
import { pathToFileURL } from 'url'
import { z } from 'zod'

import { validateMarkdown } from '../src/components/shared/components/rich-math-editor/utils/markdown-pipeline'
import { doubleControlEscapes } from '../src/components/shared/utils/string-utils'
import { runValidator, writeJsonAndExit } from './validation-runner'

/** A property with no text to render, listed because the objects refuse the ones they don't know */
const unread = z.unknown().optional()

/** A line or a remark of a proposal */
const lineSchema = z.strictObject({
  text: z.string(),
  points: unread,
  messages: unread,
  message: unread,
  category: unread,
})

/** The proposal for one solution */
const proposalSchema = z.strictObject({
  entryId: z.string(),
  summary: z.string(),
  needsDecision: z.string().nullish(),
  feedbackIdeas: z.string().nullish(),
  theirWork: z.array(lineSchema),
  help: z.array(lineSchema),
  missing: z.array(lineSchema),
  remarks: z.array(lineSchema),
})

/**
 * A results file. A property nobody listed is refused, so a text added or renamed in the files never
 * goes unchecked.
 */
const resultsSchema = z.strictObject({
  problem: unread,
  gitCommit: unread,
  finishedAt: unread,
  scheme: z.string(),
  proposals: z.array(proposalSchema),
})

/** One text of a results file */
type ResultsText = {
  /** The entry of the proposal the text is in, null for the scheme */
  entryId: string | null
  /** The path to the text, inside its proposal when it is in one */
  field: string
  /** The markdown itself */
  text: string
}

/** A text the site can't render */
type UnrenderedText = Pick<ResultsText, 'entryId' | 'field'> & {
  /** Why it doesn't render */
  reason: string
}

/**
 * Lists every text of one proposal.
 *
 * @param proposal - The proposal.
 *
 * @returns Each text under its path, the absent ones left out.
 */
function textsOf(proposal: z.infer<typeof proposalSchema>): ResultsText[] {
  // The texts that stand alone, apart from the lists of lines and remarks
  const { entryId, summary, needsDecision, feedbackIdeas, ...lists } = proposal

  // Each standalone text that is there
  const standalone = Object.entries({ summary, needsDecision, feedbackIdeas }).flatMap(
    ([field, text]) => (text ? [{ entryId, field, text }] : [])
  )

  // Each line's and remark's text, by its place in its list
  const listed = Object.entries(lists).flatMap(([list, lines]) =>
    lines.map(({ text }, index) => ({ entryId, field: `${list}[${index}].text`, text }))
  )

  // Both kinds together
  return [...standalone, ...listed]
}

/**
 * Finds the texts of a results file the site can't render.
 *
 * @param json - The file's text.
 *
 * @returns Each text at fault with the reason, none when everything renders.
 */
export async function findUnrenderedTexts(json: string): Promise<UnrenderedText[]> {
  // The file read the way the upload reads it
  const results = resultsSchema.parse(JSON.parse(doubleControlEscapes(json)))

  // Every text of the file, the scheme belonging to no proposal
  const texts: ResultsText[] = [
    { entryId: null, field: 'scheme', text: results.scheme },
    ...results.proposals.flatMap(textsOf),
  ]

  // Each text run through the site's own pipeline
  const checked = await Promise.all(
    texts.map(async ({ entryId, field, text }) => ({
      entryId,
      field,
      result: await validateMarkdown(text),
    }))
  )

  // Only the ones that failed, with why
  return checked.flatMap(({ entryId, field, result }) =>
    result.ok ? [] : [{ entryId, field, reason: result.error }]
  )
}

/**
 * Checks the file named on the command line, prints what doesn't render and exits.
 *
 * @param argv - CLI arguments after the script name.
 */
async function runCli(argv: string[]): Promise<void> {
  // Outputting JSON?
  const jsonMode = argv.includes('--json')

  // Which results file?
  const fileArgument = argv.find((argument) => !argument.startsWith('--'))

  // The file is the one required argument
  if (fileArgument === undefined) {
    // Say how to call it
    console.error('Usage: npm run pre-grading:validate -- <results.json> [--json]')

    // Nothing to check
    process.exit(1)
  }

  // A relative path starts where the command was typed, which npm keeps in INIT_CWD
  const filePath = path.resolve(process.env.INIT_CWD ?? process.cwd(), fileArgument)

  // What the site can't render
  const findings = await findUnrenderedTexts(fs.readFileSync(filePath, 'utf8'))

  // --json gives a caller the findings and nothing else
  if (jsonMode) {
    writeJsonAndExit(findings, findings.length === 0 ? 0 : 1)

    // The exit comes once the write is flushed
    return
  }

  // A person gets one line per finding
  runValidator(
    {
      validating: filePath,
      success: 'Every text renders',
      failure: "Some texts won't render",
    },
    () =>
      findings.map(
        ({ entryId, field, reason }) => `❌ ${entryId ? `${entryId} ` : ''}${field}: ${reason}`
      )
  )
}

// Run the CLI only when this file is the process entry point, never on import (e.g. from tests)
if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  void runCli(process.argv.slice(2)).catch((error: unknown) => {
    // A file which doesn't read as results fails the run
    console.error(error)
    process.exit(1)
  })
}
