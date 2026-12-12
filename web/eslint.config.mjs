import tsParser from '@typescript-eslint/parser'
import tsPlugin from '@typescript-eslint/eslint-plugin'
import importPlugin from 'eslint-plugin-import'
import jsxA11yPlugin from 'eslint-plugin-jsx-a11y'
import simpleImportSort from 'eslint-plugin-simple-import-sort'
import globals from 'globals'
import nextPlugin from '@next/eslint-plugin-next'
import reactPlugin from 'eslint-plugin-react'
import reactHooksPlugin from 'eslint-plugin-react-hooks'
import prettierConfig from 'eslint-config-prettier'
import betterTailwindPlugin from 'eslint-plugin-better-tailwindcss'
import { getDefaultSelectors } from 'eslint-plugin-better-tailwindcss/api/defaults'
import jsoncPlugin from 'eslint-plugin-jsonc'
import * as jsoncParser from 'jsonc-eslint-parser'

/** What to reach for instead of a z-index of one's own. */
const Z_LADDER_MESSAGE =
  'Pick a rung of the stacking ladder instead of a z-index: z-sticky, z-sheet, z-header, z-overlay, z-floating, z-notification or z-tooltip, all defined in globals.css.'

/** What marks keyboard focus in place of a ring of one's own. */
const FOCUS_RING_MESSAGE =
  'Keyboard focus is the global :focus-visible outline in globals.css. Use focus-ring-inset inside a box that clips it, focus-ring-for-input on a row or chip marking its input, focus-ring-data-focus on a HeadlessUI control, or focus:outline-hidden on an element that shows focus its own way.'

/** What to reach for instead of a class string shared through an export. */
const EXPORTED_CLASS_STRING_MESSAGE =
  'Share a look through a component with a prop, never an exported class string, whose every caller builds its own element and appends its own overrides. One trait worn by unlike elements is a Tailwind @utility in globals.css.'

/** An exported const. */
const EXPORTED_CONST = 'ExportNamedDeclaration > VariableDeclaration > VariableDeclarator'

/** A const named for the classes it holds. */
const NAMED_FOR_CLASSES = '[id.name=/_CLASS(ES|_NAME)?$/]'

/** An exported const not named for the classes it holds. */
const EXPORTED_CONST_NAMED_OTHERWISE = `${EXPORTED_CONST}:not(${NAMED_FOR_CLASSES})`

/** A const holding one plain class name, the shape of a marker some code reads back. */
const ONE_CLASS_NAME = "[init.type='Literal'][init.value=/^[a-z][a-z0-9-]*$/]"

/**
 * A string of several all-lowercase words, one of them hyphenated or behind a variant, the shape of a
 * class list. A phrase of plain lowercase words passes.
 */
const LOWERCASE_WORDS = '/^(?=.*[-:])[^A-Z\\s]+(\\s+[^A-Z\\s]+)+$/'

/** What to reach for instead of a Tailwind palette colour. */
const PALETTE_COLOUR_MESSAGE =
  'A colour comes from a theme token in globals.css, such as text-theorem-light or bg-accent-blue/tint. A palette colour such as green-300 is written only there, inside a token or a @utility.'

/** A Tailwind palette colour, a hue and its shade. */
const PALETTE_COLOUR =
  '/\\b(slate|gray|zinc|neutral|stone|red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose|mauve|olive|mist|taupe)-(50|[1-9]00|950)\\b/'

/** What to reach for instead of an opacity picked by hand. */
const OPACITY_STEP_MESSAGE =
  'A colour takes its strength from a role named in globals.css, never an opacity of its own: a neutral role such as border-hairline, hover:bg-hover, bg-wash or bg-panel, or a hue step such as bg-error/tint or border-brand/edge.'

/** What a neutral colour takes in place of a hue step. */
const NEUTRAL_STEP_MESSAGE =
  'A neutral colour takes a role token, such as border-hairline, bg-wash or bg-panel. The named steps such as /tint are for hues.'

/**
 * The start of a colour utility, behind any variants. A slash can't stand in an esquery regex, so the patterns built
 * on this one write it as \u002F.
 */
const COLOUR_UTILITY =
  '(^|[\\s:!])-?(bg|text|border(-[trblxyse])?|ring(-offset)?|inset-ring|outline|divide|fill|stroke|from|via|to|shadow|inset-shadow|drop-shadow|text-shadow|decoration|placeholder|caret|accent)-'

/**
 * A colour utility, named or written out as an arbitrary value such as [#fff] or (--x), with a number, an
 * arbitrary value, a variable or an element's strength for its opacity. A text or shadow size's modifier passes,
 * and so does currentColor, which no role can name.
 */
const HAND_PICKED_OPACITY = `/${COLOUR_UTILITY}(?!current\\u002F)(?!(2xs|xs|sm|base|md|lg|xl|[2-9]xl|none|inner)\\u002F)([a-z][a-z0-9-]*|\\[(#|var\\(|rgb|hsl|oklch|oklab|color-mix)[^\\]]*\\]|\\(--[a-z0-9-]+\\))\\u002F([0-9[(]|dim\\b|disabled\\b)/`

/** What an element is set back with, in place of an opacity picked by hand. */
const ELEMENT_OPACITY_MESSAGE =
  'An element is set back with opacity-dim while it is still read, and faded with opacity-disabled while it is out of play. Other opacity goes on an element only as 0 or 100. A colour fades through a role instead, such as bg-wash-strong or text-faint.'

/** An element's opacity utility, behind any variants, that is not 0, 100, the dim or the disabled. */
const ELEMENT_OPACITY = '/(^|\\s)([^\\s]*:)?!?opacity-(?!(0|100|dim|disabled)(\\s|$))/'

/** A neutral colour with a named step. */
const STEPPED_NEUTRAL = `/${COLOUR_UTILITY}(foreground|surface(-raised|-inset)?|background|muted(-foreground)?)\\u002F[a-z]/`

/** What to reach for instead of the base status hue as text colour. */
const STATUS_TEXT_MESSAGE =
  'Text in a status hue takes its light step: text-error-light, text-warning-light or text-success-light. The base hue is too dim for text on the dark surfaces, and stays for fills, tints and edges such as bg-error/tint.'

/**
 * A status hue's base colour as text, behind any variants and with any opacity or important mark after it. The
 * light and foreground steps pass.
 */
const STATUS_TEXT = '/(^|[\\s:!])text-(error|warning|success)($|[\\s\\u002F!])/'

/** What to reach for instead of an exported record of class strings. */
const EXPORTED_CLASS_RECORD_MESSAGE =
  'Keep a record of class strings private to the component that draws it, and let callers pass the kind as a prop. A record exported for callers to put on their own elements is a class string shared by export.'

/**
 * A string holding at least one Tailwind utility: a known utility name behind any variants, or an arbitrary
 * property such as [--x:y].
 */
const HOLDS_UTILITY =
  '/(^|\\s)(([a-z0-9-]+|\\[[^\\]]+\\]):)*(-?(bg|text|border|ring|shadow|from|via|to|fill|stroke|outline|decoration|divide|p[xytrbl]?|m[xytrbl]?|gap|space-[xy]|rounded|w|h|size|min-w|max-w|min-h|max-h|inset|top|left|right|bottom|flex|grid|font|leading|tracking|opacity|z|justify|items|self|place|overflow|cursor|aspect|basis|whitespace|animate|duration|ease|translate|scale|rotate)-|\\[--)/'

/** A property anywhere inside an exported const's object. */
const EXPORTED_OBJECT_PROPERTY = `${EXPORTED_CONST} ObjectExpression > Property`

/**
 * The ban on class strings a pattern matches, as one entry for a plain string and one for a piece of a template
 * literal, the two forms a class list takes in the code.
 *
 * @param pattern The banned shape, as an esquery regex.
 * @param message What the lint error says.
 * @returns The entry for a plain string and the entry for a template piece, both carrying the message.
 */
const classStringBans = (pattern, message) => [
  // The pattern in a plain string
  { selector: `Literal[value=${pattern}]`, message },
  // The pattern in a piece of a template literal
  { selector: `TemplateElement[value.raw=${pattern}]`, message },
]

/** The house's syntax bans, for every file. */
const SYNTAX_BANS = [
  // Keep the stacking ladder in globals.css the only place that picks a z-index; it says why.
  // Page content stays on z-0 / z-10 / z-20, below the ladder's floor.
  ...classStringBans('/\\bz-(?!0\\b|10\\b|20\\b)(\\d|\\[)/', Z_LADDER_MESSAGE),
  // Keep keyboard focus on the one outline globals.css draws. A ring or outline on an element's own
  // focus variant is a second mark, and outline-none hides the shared one. An outline is also the only
  // mark a forced-colors theme keeps. A has-[...:focus-visible] variant passes, which is how a field's
  // frame shows the focus of the field inside it.
  ...classStringBans(
    '/focus(-visible)?(:[a-z-]+)*:-?(ring|outline)(?!-hidden)/',
    FOCUS_RING_MESSAGE
  ),
  ...classStringBans('/\\boutline-none\\b/', FOCUS_RING_MESSAGE),
  // Keep a shared look in a component or a Tailwind @utility, never in an exported class string: a
  // const named for classes, a string shaped like a class list or a cn or cva call under any other
  // name, or a function named for the classes it returns.
  {
    selector: `${EXPORTED_CONST}${NAMED_FOR_CLASSES}:not(${ONE_CLASS_NAME})`,
    message: EXPORTED_CLASS_STRING_MESSAGE,
  },
  {
    selector: `${EXPORTED_CONST_NAMED_OTHERWISE} > Literal.init[value=${LOWERCASE_WORDS}]`,
    message: EXPORTED_CLASS_STRING_MESSAGE,
  },
  {
    selector: `${EXPORTED_CONST_NAMED_OTHERWISE} > TemplateLiteral.init > TemplateElement[value.raw=${LOWERCASE_WORDS}]`,
    message: EXPORTED_CLASS_STRING_MESSAGE,
  },
  {
    selector: `${EXPORTED_CONST_NAMED_OTHERWISE} > CallExpression.init[callee.name=/^(cn|cva)$/]`,
    message: EXPORTED_CLASS_STRING_MESSAGE,
  },
  {
    selector: 'ExportNamedDeclaration > FunctionDeclaration[id.name=/Class(es|Name)?$/]',
    message: EXPORTED_CLASS_STRING_MESSAGE,
  },
  // Keep every colour in a theme token: a palette colour is written only in globals.css, which this
  // rule never reads.
  ...classStringBans(PALETTE_COLOUR, PALETTE_COLOUR_MESSAGE),
  // Keep every colour's strength on a named role, so one job looks the same everywhere: a neutral takes a role
  // token, a hue a named step, both defined in globals.css.
  ...classStringBans(HAND_PICKED_OPACITY, OPACITY_STEP_MESSAGE),
  ...classStringBans(STEPPED_NEUTRAL, NEUTRAL_STEP_MESSAGE),
  // Keep a whole element's opacity to the two named strengths, so what is set back looks the same everywhere.
  ...classStringBans(ELEMENT_OPACITY, ELEMENT_OPACITY_MESSAGE),
  // Keep text in a status hue readable: the contrast test holds each pairing to WCAG AA, and the light steps are
  // the ones that pass.
  ...classStringBans(STATUS_TEXT, STATUS_TEXT_MESSAGE),
]

/**
 * The ban on a per-kind record of class strings exported for callers to put on their own elements, at whatever
 * depth the strings sit in it. Keep the record inside the component that reads it.
 */
const EXPORTED_CLASS_RECORD_BANS = [
  {
    selector: `${EXPORTED_OBJECT_PROPERTY} > Literal.value[value=${HOLDS_UTILITY}]`,
    message: EXPORTED_CLASS_RECORD_MESSAGE,
  },
  {
    selector: `${EXPORTED_OBJECT_PROPERTY} > TemplateLiteral.value > TemplateElement[value.raw=${HOLDS_UTILITY}]`,
    message: EXPORTED_CLASS_RECORD_MESSAGE,
  },
]

/** The values read from a variable named for classes: a class list, or a record of class lists. */
const CLASS_VALUES = [{ type: 'strings' }, { type: 'objectValues' }]

/**
 * Places classes are written that the plugin's defaults miss: a prop, a variable or a record's property named for
 * the classes it holds. The defaults already read className, cn and cva. A name pattern has to match the whole name.
 */
const CLASS_HOLDERS = [
  // A prop such as buttonClassName
  { kind: 'attribute', name: '^[a-zA-Z]*ClassName$' },
  // A constant such as ACTION_CLASS
  { kind: 'variable', name: '^[A-Z0-9_]+_CLASS(ES|_NAME)?$', match: CLASS_VALUES },
  // A local such as rowClass
  { kind: 'variable', name: '^[a-zA-Z]*(Class|ClassName|Classes)$', match: CLASS_VALUES },
  // A property such as controlClass in a constant record. Constants only, since the plugin reads every value under
  // a key computed by a call, whatever the path pattern says
  {
    kind: 'variable',
    name: '^[A-Z][A-Z0-9_]*$',
    match: [{ type: 'objectValues', path: '(Class|ClassName|Classes)$' }],
  },
]

/**
 * Classes styled by plain CSS, which the unknown-class rule skips. Each pattern matches a whole name, so a misspelled
 * one still fails.
 */
const PLAIN_CSS_CLASSES = [
  // The stylesheet in globals.css for typeset text and its math. Like Tailwind Typography's prose, it styles the HTML
  // inside the element
  '^math-(typography|prose|reference|conversation|compact|trim-edges|flush-lists|display|inline|nowrap)$',
  // A footnote's popover, styled in the math-typography stylesheet
  '^footnote-popover$',
  // The class of the flag-icons package
  '^fi$',
  // FloatingMath's own styles, written in the component
  '^(floating-math|floating-math-container|magnetic)$',
  // The hero figure's own style, written in the component
  '^hero-fig-dot$',
]

const config = [
  {
    ignores: [
      'node_modules/**',
      '.next/**',
      'out/**',
      'build/**',
      'next-env.d.ts',
      'dist/**',
      'coverage/**',
      'public/**',
    ],
  },
  // React configuration
  {
    files: ['**/*.{js,jsx,ts,tsx}'],
    plugins: {
      react: reactPlugin,
      'react-hooks': reactHooksPlugin,
      '@next/next': nextPlugin,
      'jsx-a11y': jsxA11yPlugin,
    },
    rules: {
      ...reactPlugin.configs.recommended.rules,
      ...reactPlugin.configs['jsx-runtime'].rules,
      // Only use the standard hooks rules, not the React Compiler rules
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'warn',
      ...nextPlugin.configs.recommended.rules,
      ...nextPlugin.configs['core-web-vitals'].rules,
      ...jsxA11yPlugin.flatConfigs.recommended.rules,
      // A list may say role="list", beside the rule's own allowance for a nav: Tailwind's base styles take a list's
      // markers away, and without them VoiceOver stops announcing it as a list
      'jsx-a11y/no-redundant-roles': ['error', { nav: ['navigation'], ul: ['list'], ol: ['list'] }],
      // Disable prop-types - TypeScript handles this
      'react/prop-types': 'off',
      // Allow display name to be inferred
      'react/display-name': 'off',
      // Allow unescaped entities (Next.js default)
      'react/no-unescaped-entities': 'off',
      // Allow styled-jsx properties (jsx, global)
      'react/no-unknown-property': ['error', { ignore: ['jsx', 'global'] }],
    },
    settings: {
      react: {
        version: 'detect',
      },
    },
  },
  // Prettier config (disables conflicting rules)
  prettierConfig,
  {
    files: ['**/*.{js,jsx,ts,tsx}'],
    languageOptions: {
      parser: tsParser,
      ecmaVersion: 'latest',
      sourceType: 'module',
      globals: { ...globals.browser, ...globals.node },
      parserOptions: {
        // Type-aware linting: pull type info from the nearest tsconfig per file
        projectService: true,
        tsconfigRootDir: import.meta.dirname,
        ecmaFeatures: {
          jsx: true,
        },
      },
    },
    plugins: {
      '@typescript-eslint': tsPlugin,
      import: importPlugin,
      'simple-import-sort': simpleImportSort,
    },
    rules: {
      // Imports
      'import/exports-last': 'off',
      'import/prefer-default-export': 'off',
      'simple-import-sort/imports': 'warn',
      'simple-import-sort/exports': 'warn',

      // TypeScript niceties
      '@typescript-eslint/consistent-type-imports': 'error',
      '@typescript-eslint/no-unused-vars': [
        'warn',
        { argsIgnorePattern: '^_', varsIgnorePattern: '^_' },
      ],
      '@typescript-eslint/no-explicit-any': 'warn',

      // Fail the build when a switch over a union/enum misses a member. A bare
      // default doesn't count as coverage, so every member needs its own case;
      // a `default: assertNever(x)` guard stays legal on an already-exhaustive switch.
      '@typescript-eslint/switch-exhaustiveness-check': [
        'error',
        { considerDefaultExhaustiveForUnions: false },
      ],

      'no-restricted-syntax': ['error', ...SYNTAX_BANS, ...EXPORTED_CLASS_RECORD_BANS],
    },
  },
  // The e2e support and specs: every syntax ban but the class-record one, since a fixture slug such as p-1 reads
  // as a utility
  {
    files: ['e2e/**/*.ts'],
    rules: {
      'no-restricted-syntax': ['error', ...SYNTAX_BANS],
    },
  },
  // Tailwind classes. A class fails when neither Tailwind nor globals.css defines it, or when its name is deprecated.
  // Two classes in one list fail when they repeat or override each other
  {
    files: ['src/**/*.{ts,tsx}'],
    plugins: { 'better-tailwindcss': betterTailwindPlugin },
    settings: {
      'better-tailwindcss': {
        cwd: import.meta.dirname,
        entryPoint: 'src/app/globals.css',
        selectors: [...getDefaultSelectors(), ...CLASS_HOLDERS],
      },
    },
    rules: {
      'better-tailwindcss/no-unknown-classes': ['error', { ignore: PLAIN_CSS_CLASSES }],
      'better-tailwindcss/no-deprecated-classes': 'error',
      'better-tailwindcss/no-conflicting-classes': 'error',
      'better-tailwindcss/no-duplicate-classes': 'error',
    },
  },
  // App dir tweak - prefer default exports (except API routes)
  {
    files: ['src/app/**/*.{js,ts,jsx,tsx}'],
    ignores: ['src/app/api/**/*.{js,ts,jsx,tsx}'],
    rules: {
      'import/prefer-default-export': 'error',
    },
  },
  // i18n translation files - enforce sorted keys for consistency
  {
    files: ['messages/*.json'],
    languageOptions: {
      parser: jsoncParser,
    },
    plugins: {
      jsonc: jsoncPlugin,
    },
    rules: {
      // Sort all keys alphabetically (recursive, case-insensitive, ascending)
      'jsonc/sort-keys': [
        'error',
        {
          pathPattern: '.*',
          order: { type: 'asc', caseSensitive: false, natural: true },
        },
      ],
    },
  },
]

export default config
