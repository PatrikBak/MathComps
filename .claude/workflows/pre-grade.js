export const meta = {
  name: 'pre-grade',
  description: 'Suggest a mark for every solution of a Mathilding round that has none yet',
  whenToUse:
    'The agents of a pre-grading run, on the input that `prepare` of the grading tool printed. The pre-grade skill has the steps around it.',
  phases: [
    { title: 'Scheme', detail: 'one agent per problem that has no marking scheme yet' },
    { title: 'Grade', detail: 'one agent per new solution' },
    { title: 'Keeper', detail: 'one agent per problem whose graders ask something of the scheme' },
    { title: 'Regrade', detail: 'every solution of a changed scheme that no person has touched' },
    { title: 'Feedback', detail: 'one agent per student' },
    { title: 'Mathilda', detail: 'one agent per share of a problem' },
  ],
}

// The input printed by the grading tool's `prepare`: each problem with its solutions and the file of its scheme, and
// each student as the solutions they wrote, by problem
const { seal, ...input } = typeof args === 'string' ? JSON.parse(args) : args
const { folder, gitCommit, problems, students } = input

/** The bytes of a text in UTF-8. */
const bytesOf = (text) =>
  Array.from(encodeURIComponent(text).matchAll(/%(..)|./g), ([character, hex]) =>
    hex ? parseInt(hex, 16) : character.charCodeAt(0)
  )

/** The CRC-32 checksum of bytes, in eight hex digits. The workflow runtime has no hashing of its own. */
function checksumOf(bytes) {
  // The checksum's polynomial, its bits reversed
  const polynomial = 0xedb88320

  // Each byte goes in one bit at a time
  let remainder = 0xffffffff
  for (const byte of bytes) {
    remainder ^= byte
    for (let bit = 0; bit < 8; bit++) {
      remainder = (remainder >>> 1) ^ (remainder & 1 ? polynomial : 0)
    }
  }

  // The bits turned over, as an unsigned number
  return (~remainder >>> 0).toString(16).padStart(8, '0')
}

// The input reaches this script by being copied out of a terminal, and `prepare` sealed it with a checksum of the rest.
// A slip anywhere stops the run before any agent is paid for
if (checksumOf(bytesOf(JSON.stringify(input))) !== seal) {
  throw new Error('The input is not the one `prepare` printed. Copy it again.')
}

// The best mark a solution can get
const TOP_MARK = 6

// A text that says something
const TEXT = { type: 'string', pattern: '\\S' }

// A value that can be absent
const orNull = (schema) => ({ anyOf: [{ type: 'null' }, schema] })

// An object with every property required, and no other
const object = (properties) => ({
  type: 'object',
  additionalProperties: false,
  required: Object.keys(properties),
  properties,
})

// A list of one shape
const list = (items, limits = {}) => ({ type: 'array', items, ...limits })

// A message by the numbers in its headings
const MESSAGE = object({
  conversation: { type: 'integer' },
  message: { type: 'integer' },
})

// The messages a point rests on, at least one
const MESSAGES = list(MESSAGE, { minItems: 1 })

// Something the student earned
const POINT = object({
  points: { type: 'integer', minimum: 1, maximum: TOP_MARK },
  text: TEXT,
  messages: MESSAGES,
})

// The suggestion for one solution
const PROPOSAL = object({
  summary: TEXT,
  needsDecision: orNull(TEXT),
  theirWork: list(POINT),
  help: list(POINT),
  missing: list(object({ text: TEXT, messages: MESSAGES })),
})

// The text of a scheme, and the judgment calls in it that a person may see differently
const SCHEME = object({ scheme: TEXT, calls: list(TEXT, { maxItems: 4 }) })

// What a grader asks of the scheme: to correct a line that gives an unfair mark, or to add one that's missing
const REQUEST = {
  anyOf: [
    object({
      kind: { const: 'Wrong' },
      schemeMark: { type: 'integer', minimum: 0, maximum: TOP_MARK },
      why: TEXT,
    }),
    object({ kind: { const: 'SaysNothing' }, why: TEXT }),
  ],
}

// What a grader answers
const GRADE = object({ proposal: PROPOSAL, request: orNull(REQUEST) })

// What the keeper of the scheme answers to the graders of the named solutions, with the new text if it changes
const rulingOn = (asking) =>
  object({
    answers: object(Object.fromEntries(asking.map((solution) => [solution, TEXT]))),
    scheme: orNull(TEXT),
  })

// What the reader of a student's whole round answers about the named problems. A habit takes two solutions to show.
const feedbackOn = (slugs, solved) =>
  object({
    ideas: object(Object.fromEntries(slugs.map((slug) => [slug, list(TEXT, { maxItems: 2 })]))),
    round: solved > 1 ? orNull(object({ problem: { enum: slugs }, text: TEXT })) : { type: 'null' },
  })

// The kinds of remarks, as the site names them
const KINDS = [
  'SaidSomethingWrong',
  'MissedTheMistake',
  'GaveAway',
  'Misunderstood',
  'PointlessQuestion',
  'Tone',
  'Other',
]

// What the reader of Mathilda's replies answers about the named solutions
const remarksOn = (solutions) =>
  object({
    remarks: list(
      object({
        solution: { enum: solutions },
        message: MESSAGE,
        category: { enum: KINDS },
        text: TEXT,
      })
    ),
  })

// The agents that never answered
const failed = []

/**
 * Ask one agent, and once more if it dies. Gives its answer under the label it ran as, and throws when nobody answered.
 *
 * @param agentType - Which agent it is.
 * @param title - The phase it shows under.
 * @param name - The label of its first try. The first word says which step it was, and `collect` of the grading tool
 *   reads that.
 * @param schema - The shape of its answer.
 * @param prompt - What it's asked.
 *
 * @returns The answer, and the label of the try that gave it.
 */
async function ask(agentType, title, name, schema, prompt) {
  // The first try, and one more
  for (const label of [name, `${name} again`]) {
    const answer = await agent(prompt, {
      agentType,
      label,
      phase: title,
      schema,
    }).catch((error) => {
      // A dead agent counts as one that said nothing
      log(`${label}: ${error?.message ?? error}`)
      return null
    })

    // The first answer counts
    if (answer) return { label, answer }

    // An agent can also die without an error
    log(`${label} gave no answer`)
  }

  // Nothing can be collected without this one, so whatever waits for it stops here
  failed.push(name)
  throw new Error(`${name} never answered`)
}

/** Ask every agent of one step at once. Throws once all are done if a call failed. */
async function askAll(asks) {
  const answered = await parallel(asks)

  // The runtime turns a call that threw into null. A dead agent has put its name in `failed` by then.
  if (answered.includes(null)) throw new Error('A call inside the script failed, and no agent died')

  // Every answer, in the order asked
  return answered
}

/** The sentence that hands an agent its files, each named by its place in the reading folder. */
const read = (names) =>
  `Read these files, all of them:\n${names.map((name) => `${folder}/reading/${name}.md`).join('\n')}`

// Each problem as it stands: who wrote its scheme, what its graders asked of it, what became of that, and each
// solution's proposal with the agents that marked it so far
const standings = problems.map((problem) => ({
  problem,
  writer: null,
  requests: [],
  ruling: null,
  settled: new Map(),
}))

/** The scheme's text where an agent of this run wrote it. Null while the one from the file stands. */
const writtenScheme = ({ writer, ruling }) => ruling?.answer.scheme ?? writer?.answer.scheme ?? null

/** What an agent needs about one problem: the rules, the problem, the scheme as it stands, and the named solutions. */
const readGraded = (standing, solutions) => {
  const { slug, scheme } = standing.problem
  const written = writtenScheme(standing)

  // A script can't write a file, so a scheme from this run goes along as text
  const names = ['problem', ...(written === null ? [scheme] : []), ...solutions]
  const files = read(['marking', ...names.map((name) => `${slug}/${name}`)])
  return written === null ? files : `${files}\n\nThe scheme:\n\n${written}`
}

/** The solutions of a problem that this run has marked, in the order of the input. */
const markedOf = ({ problem, settled }) => problem.solutions.filter(({ code }) => settled.has(code))

/** Put down a grader's proposal for a solution. */
const record = ({ settled }, solution, { label, answer: { proposal } }) =>
  settled.set(solution, { proposal, steps: [...(settled.get(solution)?.steps ?? []), label] })

/** Write the scheme of a problem that has none. */
const writeScheme = ({ problem: { slug, solutions } }) =>
  ask(
    'pre-grade-scheme',
    'Scheme',
    `scheme ${slug}`,
    SCHEME,
    `Write the marking scheme for ${slug}. ` +
      read([
        'marking',
        ...['problem', ...solutions.map(({ code }) => code)].map((name) => `${slug}/${name}`),
      ])
  )

/**
 * Mark solutions, each by a grader of its own.
 *
 * @param step - The first word of the graders' labels.
 * @param title - The phase they show under.
 * @param places - The solutions, each with the standing of its problem.
 *
 * @returns What each grader answered, its request too, in the order of the solutions.
 */
async function grade(step, title, places) {
  const gradings = await askAll(
    places.map(
      ({ standing, solution }) =>
        () =>
          ask(
            'pre-grade-grader',
            title,
            `${step} ${standing.problem.slug} ${solution}`,
            GRADE,
            `Mark solution ${solution}. ${readGraded(standing, [solution])}`
          )
    )
  )

  // The marks go in by the order of the solutions, whoever was done first
  places.forEach(({ standing, solution }, index) => record(standing, solution, gradings[index]))

  // Whoever needs the requests takes them from here
  return gradings
}

/** Answer what the graders of one problem ask of its scheme. */
const rule = (standing) => {
  const { problem, requests, settled } = standing
  const asking = requests.map(({ solution }) => solution)

  // The marks this run has given, for whoever weighs a new line against the old ones
  const marks = markedOf(standing).map(({ code }) => ({
    solution: code,
    ...settled.get(code).proposal,
  }))

  // The agent that looks after the scheme
  return ask(
    'pre-grade-keeper',
    'Keeper',
    `keeper ${problem.slug}`,
    rulingOn(asking),
    `Answer what the graders ask of the scheme of ${problem.slug}. ${readGraded(standing, asking)}\n\n` +
      `The requests:\n${JSON.stringify(requests)}\n\n` +
      `The marks they have just given:\n${JSON.stringify(marks)}\n\n` +
      `You can open any other solution too. They are in ${folder}/reading/${problem.slug}/, each under its name with ` +
      `.md after it: ${problem.solutions.map(({ code }) => code).join(', ')}`
  )
}

/** The solutions of a problem in one of the given states, each with the problem it belongs to. */
const placesIn = (standing, states) =>
  standing.problem.solutions
    .filter(({ state }) => states.includes(state))
    .map(({ code }) => ({ standing, solution: code }))

/** The student's solutions this run has marked, each as its problem with the proposal. */
const markedBy = (student) =>
  standings
    .filter(({ problem, settled }) => settled.has(student[problem.slug]))
    .map(({ problem, settled }) => ({
      problem: problem.slug,
      ...settled.get(student[problem.slug]).proposal,
    }))

/** Suggest what to tell one student, from everything they wrote in the round. */
async function advise(student) {
  const marked = markedBy(student)
  const slugs = marked.map(({ problem }) => problem)

  // Everything they wrote, each solution after its problem. One from an earlier run brings the ideas it got then.
  const files = Object.entries(student).flatMap(([slug, solution]) => [
    `${slug}/problem`,
    `${slug}/${solution}`,
    ...(slugs.includes(slug) ? [] : [`${slug}/${solution}-ideas`]),
  ])

  // The ideas for the marked ones
  const { label } = await ask(
    'pre-grade-feedback',
    'Feedback',
    `feedback ${Object.values(student)[0]}`,
    feedbackOn(slugs, Object.keys(student).length),
    `Suggest what to tell the student who wrote these solutions. ${read(['marking', ...files])}\n\n` +
      `Give ideas for the problems marked here, and only for them:\n${JSON.stringify(marked)}`
  )

  // Whose ideas they are, and which agent has them
  return { student, label }
}

/** Cut solutions into even shares, each about small enough for one reader. */
function shareOut(solutions) {
  // How much conversation one reader gets
  const cap = 50_000

  // As many shares as that asks for
  const total = solutions.reduce((sofar, { length }) => sofar + length, 0)
  const count = Math.ceil(total / cap)
  const shares = Array.from({ length: count }, () => [])

  // Each solution goes into the share its first character falls into
  let done = 0
  for (const { code, length } of solutions) {
    shares[Math.floor((done * count) / total)].push(code)
    done += length
  }

  // One long solution can leave the share after it empty
  return shares.filter((share) => share.length > 0)
}

/**
 * Note the replies of Mathilda a grader would stop at, in one share of a problem.
 *
 * @param slug - The problem.
 * @param share - The solutions in the share.
 * @param index - Which share of the problem it is, from zero.
 *
 * @returns The problem, and the label of the agent that has the remarks.
 */
async function watch(slug, share, index) {
  // Mathilda knew the hints, so her reader gets them too
  const files = ['problem', 'hints', ...share].map((name) => `${slug}/${name}`)

  // The remarks on this share
  const { label } = await ask(
    'pre-grade-mathilda',
    'Mathilda',
    `mathilda ${slug} ${index + 1}`,
    remarksOn(share),
    `Note the replies of Mathilda a grader would stop at. ${read(['marking', ...files])}`
  )

  // Which agent has them
  return { slug, label }
}

/**
 * Take the round from its new solutions to their proposals, feedback and remarks.
 *
 * Each step waits for the one before it on every problem. A resumed run finds an agent's answer by its place in the
 * order asked, so that order can't depend on who is done first. A step with a gap also stops the round before the
 * next one is paid for.
 */
async function markRound() {
  // A problem nobody has marked before needs a scheme first
  const bare = standings.filter(({ problem }) => !problem.scheme)
  const schemes = await askAll(bare.map((standing) => () => writeScheme(standing)))
  bare.forEach((standing, index) => {
    standing.writer = schemes[index]
  })

  // Every new solution gets its own grader
  const places = standings.flatMap((standing) => placesIn(standing, ['new']))
  const gradings = await grade('grade', 'Grade', places)

  // What the graders ask of the schemes
  places.forEach(({ standing, solution }, index) => {
    const { request } = gradings[index].answer

    // Most graders ask nothing
    if (request) standing.requests.push({ solution, ...request })
  })

  // Everything asked of a scheme is answered together, once
  const questioned = standings.filter(({ requests }) => requests.length > 0)
  const rulings = await askAll(questioned.map((standing) => () => rule(standing)))
  questioned.forEach((standing, index) => {
    standing.ruling = rulings[index]
  })

  // A changed scheme holds for everybody, so it marks each solution again unless a person has touched the marked one
  await grade(
    'regrade',
    'Regrade',
    questioned
      .filter(({ ruling }) => ruling.answer.scheme !== null)
      .flatMap((standing) => placesIn(standing, ['new', 'open']))
  )

  // The ideas for every student with a new mark, which need the final ones
  const advised = students.filter((student) => markedBy(student).length > 0)
  const feedback = await askAll(advised.map((student) => () => advise(student)))

  // The remarks on Mathilda, share by share
  const remarks = await askAll(
    standings.flatMap((standing) =>
      shareOut(markedOf(standing)).map(
        (share, index) => () => watch(standing.problem.slug, share, index)
      )
    )
  )

  // Which agents have the last word on what. The texts stay in the run's journal, where `collect` picks them up.
  return {
    gitCommit,
    problems: standings.map(({ problem: { slug, scheme }, writer, ruling, settled }) => ({
      slug,
      scheme,
      writer: writer?.label ?? null,
      steps: Object.fromEntries([...settled].map(([solution, { steps }]) => [solution, steps])),
      ruling: ruling?.label ?? null,
      feedback: Object.fromEntries(
        feedback
          .filter(({ student }) => settled.has(student[slug]))
          .map(({ student, label }) => [student[slug], label])
      ),
      remarks: remarks.filter((remark) => remark.slug === slug).map(({ label }) => label),
    })),
    failed,
  }
}

// The round, or the agents that never answered
try {
  return await markRound()
} catch (error) {
  // A run with a gap can't be collected, only resumed
  if (failed.length > 0) return { failed }

  // Anything else is a fault of this script
  throw error
}
