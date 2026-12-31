import { existsSync, readFileSync } from 'node:fs'
import path from 'node:path'

import { describe, expect, it } from 'vitest'
import { z } from 'zod'

/** The workflow script. */
const SCRIPT = path.join(__dirname, '../../../.claude/workflows/pre-grade.js')

/** Where the agents are defined, a file each. */
const AGENTS_FOLDER = path.join(__dirname, '../../../.claude/agents')

/** Where a solution stands before a run: nobody suggested a mark yet, or somebody may do it again, or nobody may. */
type State = 'new' | 'open' | 'kept'

/**
 * A solution as the workflow gets it.
 *
 * @param code - Its name.
 * @param state - Where it stands.
 * @param length - The length of its page.
 *
 * @returns The solution.
 */
const solutionOf = (code: string, state: State, length = 1000) => ({ code, length, state })

/**
 * A round in the middle of its run, with the seal the grading tool puts on it. One problem has been marked before and
 * one is new. A third one has nothing new, so it only shows in what the students wrote.
 */
const INPUT = {
  folder: '/kolo/žiaci',
  gitCommit: 'abc',
  problems: [
    {
      slug: 'sum',
      scheme: 'scheme-1a2b3c4d',
      solutions: [
        solutionOf('ana', 'new'),
        solutionOf('ben', 'new'),
        solutionOf('cid', 'open'),
        solutionOf('dan', 'kept'),
      ],
    },
    {
      slug: 'product',
      scheme: null,
      solutions: [solutionOf('ana', 'new'), solutionOf('bob', 'new')],
    },
  ],
  students: [
    { sum: 'ana', product: 'ana', other: 'ana' },
    { sum: 'ben', product: 'bob' },
    { sum: 'cid', other: 'eva' },
  ],
  seal: '9d9df9af',
}

/** Three problems with a lot to read, sealed the same way. */
const LONG_INPUT = {
  folder: '/round',
  gitCommit: 'abc',
  problems: [
    {
      slug: 'even',
      scheme: 'scheme',
      solutions: ['ann', 'bea', 'cat', 'dot', 'eve', 'fay', 'gil'].map((code) =>
        solutionOf(code, 'new', 20_000)
      ),
    },
    {
      slug: 'uneven',
      scheme: 'scheme',
      solutions: [solutionOf('ann', 'new', 120_000), solutionOf('bea', 'new', 10_000)],
    },
    {
      slug: 'mixed',
      scheme: 'scheme',
      solutions: [solutionOf('ann', 'new', 1000), solutionOf('bea', 'kept', 90_000)],
    },
  ],
  students: [],
  seal: '521fb83b',
}

/** What a made-up agent answers under its label, or null when it dies. It can also throw, or take its time. */
type Answer = (label: string) => unknown

/** What a script asks of an agent beside its prompt, as far as these tests look at it. */
type AgentOptions = {
  /** Which agent it is. */
  agentType: string
  /** The name it runs under. */
  label: string
  /** The shape its answer has to have. */
  schema: Parameters<typeof z.fromJSONSchema>[0]
}

/** A finished run of a workflow. */
type Run = {
  /** What the script returned. */
  result: unknown
  /** The prompt of every agent asked, by its label, in the order asked. */
  prompts: Map<string, string>
}

/**
 * Runs the workflow the way Claude Code does, with a function answering in place of the agents.
 *
 * @param input - The script's args.
 * @param answer - What each agent answers.
 *
 * @returns The finished run.
 */
async function runWorkflow(input: unknown, answer: Answer): Promise<Run> {
  // The runtime takes the export off and runs the rest as the body of an async function
  const source = readFileSync(SCRIPT, 'utf8')
  const AsyncFunction = (async () => {}).constructor as FunctionConstructor
  const script = AsyncFunction(
    'args',
    'agent',
    'parallel',
    'log',
    'phase',
    source.replace('export const meta', 'const meta')
  )

  // Every agent's prompt, and the answers a real agent couldn't have given
  const prompts = new Map<string, string>()
  const misfits: string[] = []

  // A function which answers for every agent
  const agent = async (prompt: string, { agentType, label, schema }: AgentOptions) => {
    // What it was asked
    prompts.set(label, prompt)

    // An agent nobody defined can't answer
    if (!existsSync(path.join(AGENTS_FOLDER, `${agentType}.md`))) misfits.push(agentType)

    // The made-up answer
    const given = await answer(label)

    // The answer has to fit what the script asked for
    if (given !== null && !z.fromJSONSchema(schema).safeParse(given).success) misfits.push(label)

    // The answer, or null from a dead agent
    return given
  }

  // A call that throws comes back as null, and every result as a JSON copy
  const parallel = (calls: (() => Promise<unknown>)[]) =>
    Promise.all(
      calls.map((call) =>
        call().then(
          (value) => JSON.parse(JSON.stringify(value ?? null)),
          () => null
        )
      )
    )

  // The run, with nobody listening to its log
  const result: unknown = await script(
    input,
    agent,
    parallel,
    () => {},
    () => {}
  )

  // The script would have swallowed a misfit as a dead agent, so it is caught here
  expect(misfits).toEqual([])

  // What came out, and what everybody was asked
  return { result, prompts }
}

/**
 * A proposal worth some points.
 *
 * @param points - The points the student earned alone.
 *
 * @returns The proposal.
 */
const proposalOf = (points: number) => ({
  summary: `Worth ${points}`,
  needsDecision: null,
  theirWork: [{ points, text: 'Work', messages: [{ conversation: 1, message: 1 }] }],
  help: [],
  missing: [],
})

/** The problems each student of the made-up round gets ideas for, by the name of their first solution. */
const MARKED: Record<string, string[]> = {
  ana: ['sum', 'product'],
  ben: ['sum', 'product'],
  cid: ['sum'],
}

/**
 * The answers of agents who all find 2 points and ask nothing of a scheme.
 *
 * @param label - The agent's label.
 *
 * @returns Its answer.
 */
function calmAnswer(label: string): unknown {
  // The first word of a label is the step, the second one the problem or the student
  const [step, subject] = label.split(' ')

  // Each step in the shape it answers in
  switch (step) {
    case 'scheme':
      return { scheme: `The first scheme of ${subject}`, calls: [] }
    case 'grade':
      return { proposal: proposalOf(2), request: null }
    case 'feedback':
      return {
        ideas: Object.fromEntries((MARKED[subject] ?? []).map((slug) => [slug, []])),
        round: null,
      }
    case 'mathilda':
      return { remarks: [] }
    default:
      throw new Error(`Nobody expected ${label}`)
  }
}

/**
 * The answers of a round where a lot happens on one problem. Two graders ask something of its scheme, and it changes.
 *
 * @param label - The agent's label.
 *
 * @returns Its answer.
 */
function busyAnswer(label: string): unknown {
  // The agents of the busy problem have answers of their own
  switch (label) {
    case 'grade sum ana':
      return {
        proposal: proposalOf(1),
        request: { kind: 'Wrong', schemeMark: 0, why: 'Too strict' },
      }
    case 'grade sum ben':
      return { proposal: proposalOf(1), request: { kind: 'SaysNothing', why: 'A new route' } }
    case 'keeper sum':
      return { answers: { ana: 'A matter of taste', ben: 'Added' }, scheme: 'The new scheme' }
    case 'regrade sum ana':
    case 'regrade sum ben':
    case 'regrade sum cid':
      return { proposal: proposalOf(5), request: null }
    case 'feedback cid':
      // Only one of their two solutions has a mark, which is enough for a word on the whole round
      return { ideas: { sum: [] }, round: { problem: 'sum', text: 'Never checks the small cases' } }
    default:
      return calmAnswer(label)
  }
}

/**
 * The files an agent was told to read.
 *
 * @param run - The run.
 * @param label - The agent's label.
 *
 * @returns Their places in the round's reading folder.
 */
const filesOf = ({ prompts }: Run, label: string) =>
  [...(prompts.get(label) ?? '').matchAll(/^\/.+\/reading\/(.+)\.md$/gm)].map(([, file]) => file)

/**
 * The marks an agent was shown.
 *
 * @param run - The run.
 * @param label - The agent's label.
 *
 * @returns The summaries of the proposals in its prompt.
 */
const marksIn = ({ prompts }: Run, label: string) => prompts.get(label)?.match(/Worth \d/g)

/**
 * The steps that asked anybody.
 *
 * @param run - The run.
 *
 * @returns The first word of each label, once each.
 */
const stepsOf = ({ prompts }: Run) => [
  ...new Set([...prompts.keys()].map((label) => label.split(' ')[0])),
]

describe('pre-grade', () => {
  it('asks nobody when the input changed on its way', async () => {
    // One solution's name with two letters swapped
    const [sum, product] = INPUT.problems
    const [ana, , ...others] = sum.solutions
    const changed = {
      ...INPUT,
      problems: [{ ...sum, solutions: [ana, solutionOf('bne', 'new'), ...others] }, product],
    }

    // Which agents were asked before it stopped
    const asked: string[] = []
    const run = runWorkflow(changed, (label) => asked.push(label))

    // It stops, and no agent was paid for
    await expect(run).rejects.toThrow()
    expect(asked).toEqual([])
  })

  it('follows a changed scheme to the end', async () => {
    // The busy round
    const run = await runWorkflow(INPUT, busyAnswer)

    // Whoever marked again
    const regrades = [...run.prompts.keys()].filter((label) => label.startsWith('regrade'))

    // Every solution but the one a person has touched
    expect(regrades).toEqual(['regrade sum ana', 'regrade sum ben', 'regrade sum cid'])

    // Each by the new text, without a word of the old one
    for (const label of regrades) {
      expect(run.prompts.get(label)).toContain('The new scheme')
      expect(run.prompts.get(label)).not.toContain('scheme-1a2b3c4d')
    }

    // The requests are weighed beside the first marks
    expect(run.prompts.get('keeper sum')).toContain('Too strict')
    expect(run.prompts.get('keeper sum')).toContain('A new route')
    expect(marksIn(run, 'keeper sum')).toEqual(['Worth 1', 'Worth 1'])

    // The ideas come from the last ones
    expect(marksIn(run, 'feedback ana')).toEqual(['Worth 5', 'Worth 2'])

    // The result names every agent that marked a solution, the last word last
    expect(run.result).toEqual({
      gitCommit: 'abc',
      problems: [
        {
          slug: 'sum',
          scheme: 'scheme-1a2b3c4d',
          writer: null,
          steps: {
            ana: ['grade sum ana', 'regrade sum ana'],
            ben: ['grade sum ben', 'regrade sum ben'],
            cid: ['regrade sum cid'],
          },
          ruling: 'keeper sum',
          feedback: { ana: 'feedback ana', ben: 'feedback ben', cid: 'feedback cid' },
          remarks: ['mathilda sum 1'],
        },
        {
          slug: 'product',
          scheme: null,
          writer: 'scheme product',
          steps: { ana: ['grade product ana'], bob: ['grade product bob'] },
          ruling: null,
          feedback: { ana: 'feedback ana', bob: 'feedback ben' },
          remarks: ['mathilda product 1'],
        },
      ],
      failed: [],
    })
  })

  it('marks by the changed text when the scheme is from the same run', async () => {
    // A grader misses a line in the scheme that was written just before
    const run = await runWorkflow(INPUT, (label) => {
      switch (label) {
        case 'grade product bob':
          return { proposal: proposalOf(1), request: { kind: 'SaysNothing', why: 'A new route' } }
        case 'keeper product':
          return { answers: { bob: 'Added' }, scheme: 'The second scheme' }
        case 'regrade product ana':
        case 'regrade product bob':
          return { proposal: proposalOf(5), request: null }
        default:
          return calmAnswer(label)
      }
    })

    // The keeper starts from the first text
    expect(run.prompts.get('keeper product')).toContain('The first scheme')

    // Whoever marks again sees only the second one
    expect(run.prompts.get('regrade product ana')).toContain('The second scheme')
    expect(run.prompts.get('regrade product ana')).not.toContain('The first scheme')
  })

  it('leaves everything from earlier runs alone when the scheme stays', async () => {
    // The same busy round, only nothing changes in the scheme
    const run = await runWorkflow(INPUT, (label) =>
      label === 'keeper sum'
        ? { answers: { ana: 'No', ben: 'No' }, scheme: null }
        : busyAnswer(label)
    )

    // Only the new solutions have a mark, and the result still says who turned the requests down
    expect(run.result).toMatchObject({
      problems: [
        {
          ruling: 'keeper sum',
          steps: { ana: ['grade sum ana'], ben: ['grade sum ben'] },
          feedback: { ana: 'feedback ana', ben: 'feedback ben' },
        },
        { ruling: null },
      ],
    })

    // Nobody is asked about the student who has nothing new
    expect(run.prompts.has('feedback cid')).toBe(false)

    // Nor about what Mathilda told them
    expect(filesOf(run, 'mathilda sum 1')).toEqual([
      'marking',
      ...['sum/problem', 'sum/hints', 'sum/ana', 'sum/ben'],
    ])
  })

  it('hands every agent the files its step needs', async () => {
    // The busy round. Nobody notices a file left out of a prompt there, the agent just works with less.
    const run = await runWorkflow(INPUT, busyAnswer)

    // The problem marked before
    const sum = ['marking', 'sum/problem', 'sum/scheme-1a2b3c4d']
    expect(filesOf(run, 'grade sum ana')).toEqual([...sum, 'sum/ana'])
    expect(filesOf(run, 'keeper sum')).toEqual([...sum, 'sum/ana', 'sum/ben'])

    // A scheme from this run is in no file, so its text goes along
    const product = ['marking', 'product/problem', 'product/ana']
    expect(filesOf(run, 'scheme product')).toEqual([...product, 'product/bob'])
    expect(filesOf(run, 'grade product ana')).toEqual(product)
    expect(run.prompts.get('grade product ana')).toContain('The first scheme of product')

    // The student's other work comes along, with the ideas an earlier run had for it
    expect(filesOf(run, 'feedback ana')).toEqual([
      'marking',
      ...['sum/problem', 'sum/ana', 'product/problem', 'product/ana'],
      ...['other/problem', 'other/ana', 'other/ana-ideas'],
    ])
  })

  it('shares out what Mathilda said on a long problem', async () => {
    // The round with a lot to read
    const run = await runWorkflow(LONG_INPUT, calmAnswer)

    /**
     * The solutions each reader of one problem got.
     *
     * @param slug - The problem.
     *
     * @returns The names, reader by reader.
     */
    const sharesOf = (slug: string) =>
      [...run.prompts.keys()]
        .filter((label) => label.startsWith(`mathilda ${slug}`))
        .map((label) =>
          filesOf(run, label)
            .slice(3)
            .map((file) => file.replace(`${slug}/`, ''))
        )

    // Everybody is read once, and no reader gets much over fifty thousand characters
    expect(sharesOf('even')).toEqual([
      ['ann', 'bea', 'cat'],
      ['dot', 'eve'],
      ['fay', 'gil'],
    ])

    // One very long solution leaves no empty share behind it
    expect(sharesOf('uneven')).toEqual([['ann'], ['bea']])

    // A solution nobody marks here doesn't count, however long it is
    expect(sharesOf('mixed')).toEqual([['ann']])
  })

  it('asks in the same order whoever is done first, so a resumed run finds its answers', async () => {
    // A function which answers later for the first problem's agents than for the second one's
    const slowly = async (label: string) => {
      // A wait nobody on the other problem has
      if (label.includes('sum')) await new Promise((resolve) => setTimeout(resolve, 5))

      // The same answer
      return busyAnswer(label)
    }

    // The same round twice
    const quick = await runWorkflow(INPUT, busyAnswer)
    const slow = await runWorkflow(INPUT, slowly)

    // Every agent gets the same prompt at the same place
    expect([...slow.prompts]).toEqual([...quick.prompts])
  })

  it('asks a dead agent once more, and collects under the name that answered', async () => {
    // A round with two dead agents
    const run = await runWorkflow(INPUT, (label) => {
      // One grader dies without a word the first time
      if (label === 'grade sum ben') return null

      // The scheme writer dies with an error
      if (label === 'scheme product') throw new Error('Died')

      // Everybody else is calm, the second tries too
      return calmAnswer(label)
    })

    // The second try is the one to collect
    expect(run.result).toMatchObject({
      failed: [],
      problems: [
        { steps: { ben: ['grade sum ben again'] } },
        { writer: 'scheme product again', steps: { ana: ['grade product ana'] } },
      ],
    })
  })

  it('stops the whole round after a step with a gap', async () => {
    // One grader dies both times
    const early = await runWorkflow(INPUT, (label) =>
      label.startsWith('grade sum ben') ? null : calmAnswer(label)
    )

    // In another round one of the last agents does
    const late = await runWorkflow(INPUT, (label) =>
      label.startsWith('feedback ben') ? null : calmAnswer(label)
    )

    // The gap is named, and nobody of a later step is paid for, on the other problem either
    expect(early.result).toEqual({ failed: ['grade sum ben'] })
    expect(stepsOf(early)).toEqual(['scheme', 'grade'])

    // The same goes for a gap near the end
    expect(late.result).toEqual({ failed: ['feedback ben'] })
    expect(stepsOf(late)).toEqual(['scheme', 'grade', 'feedback'])
  })
})
