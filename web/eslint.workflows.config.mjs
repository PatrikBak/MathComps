import tsParser from '@typescript-eslint/parser'

/** What the workflow runtime hands a script. */
const RUNTIME_GLOBALS = [
  'args',
  'agent',
  'budget',
  'log',
  'parallel',
  'phase',
  'pipeline',
  'workflow',
]

/** Why a script can't ask for the time or a random number. */
const NOT_REPEATABLE_MESSAGE =
  'The workflow runtime throws here, since a resumed run has to ask for the same things again. Pass the value in through args.'

/** The rules for the Claude Code workflows in .claude/workflows. */
const config = [
  {
    files: ['**/*.js'],
    linterOptions: { reportUnusedDisableDirectives: 'error' },
    languageOptions: {
      // The runtime runs a script as the body of a function, so it may return at the top. ESLint's own parser refuses
      // that in a file with an export.
      parser: tsParser,
      ecmaVersion: 'latest',
      sourceType: 'module',
      globals: Object.fromEntries(RUNTIME_GLOBALS.map((name) => [name, 'readonly'])),
    },
    rules: {
      'array-callback-return': 'error',
      'no-const-assign': 'error',
      'no-dupe-keys': 'error',
      'no-redeclare': 'error',
      'no-shadow': 'error',
      'no-undef': 'error',
      'no-unreachable': 'error',
      'no-unused-vars': 'error',
      // A function may call what stands further down, since it runs later
      'no-use-before-define': ['error', { functions: false, variables: false }],
      'no-restricted-properties': [
        'error',
        { object: 'Date', property: 'now', message: NOT_REPEATABLE_MESSAGE },
        { object: 'Math', property: 'random', message: NOT_REPEATABLE_MESSAGE },
      ],
      'no-restricted-syntax': [
        'error',
        {
          selector: "NewExpression[callee.name='Date'][arguments.length=0]",
          message: NOT_REPEATABLE_MESSAGE,
        },
      ],
    },
  },
]

export default config
