import tsParser from '@typescript-eslint/parser'
import tsPlugin from '@typescript-eslint/eslint-plugin'
import importPlugin from 'eslint-plugin-import'
import simpleImportSort from 'eslint-plugin-simple-import-sort'
import globals from 'globals'
import nextPlugin from '@next/eslint-plugin-next'
import reactPlugin from 'eslint-plugin-react'
import reactHooksPlugin from 'eslint-plugin-react-hooks'
import prettierConfig from 'eslint-config-prettier'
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

/** A const holding one plain class name, the shape of a marker some code reads back. */
const ONE_CLASS_NAME = "[init.type='Literal'][init.value=/^[a-z][a-z0-9-]*$/]"

/**
 * A string of several all-lowercase words, one of them hyphenated or behind a variant, the shape of a
 * class list. A phrase of plain lowercase words passes.
 */
const LOWERCASE_WORDS = '/^(?=.*[-:])[^A-Z\\s]+(\\s+[^A-Z\\s]+)+$/'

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
    },
    rules: {
      ...reactPlugin.configs.recommended.rules,
      ...reactPlugin.configs['jsx-runtime'].rules,
      // Only use the standard hooks rules, not the React Compiler rules
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'warn',
      ...nextPlugin.configs.recommended.rules,
      ...nextPlugin.configs['core-web-vitals'].rules,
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

      // Keep the stacking ladder in globals.css the only place that picks a z-index; it says why.
      // Page content stays on z-0 / z-10 / z-20, below the ladder's floor. A class list reaches the
      // rule as a plain string or as a piece of a template literal, hence the pair.
      'no-restricted-syntax': [
        'error',
        {
          selector: 'Literal[value=/\\bz-(?!0\\b|10\\b|20\\b)(\\d|\\[)/]',
          message: Z_LADDER_MESSAGE,
        },
        {
          selector: 'TemplateElement[value.raw=/\\bz-(?!0\\b|10\\b|20\\b)(\\d|\\[)/]',
          message: Z_LADDER_MESSAGE,
        },
        // Keep keyboard focus on the one outline globals.css draws. A ring or outline on an element's own
        // focus variant is a second mark, and outline-none hides the shared one. An outline is also the only
        // mark a forced-colors theme keeps. A has-[...:focus-visible] variant passes, which is how a field's
        // frame shows the focus of the field inside it.
        {
          selector: 'Literal[value=/focus(-visible)?(:[a-z-]+)*:-?(ring|outline)(?!-hidden)/]',
          message: FOCUS_RING_MESSAGE,
        },
        {
          selector:
            'TemplateElement[value.raw=/focus(-visible)?(:[a-z-]+)*:-?(ring|outline)(?!-hidden)/]',
          message: FOCUS_RING_MESSAGE,
        },
        {
          selector: 'Literal[value=/\\boutline-none\\b/]',
          message: FOCUS_RING_MESSAGE,
        },
        {
          selector: 'TemplateElement[value.raw=/\\boutline-none\\b/]',
          message: FOCUS_RING_MESSAGE,
        },
        // Keep a shared look in a component or a Tailwind @utility, never in an exported class string: a
        // const named for classes, a string shaped like a class list or a cn or cva call under any other
        // name, or a function named for the classes it returns.
        {
          selector: `${EXPORTED_CONST}${NAMED_FOR_CLASSES}:not(${ONE_CLASS_NAME})`,
          message: EXPORTED_CLASS_STRING_MESSAGE,
        },
        {
          selector: `${EXPORTED_CONST}:not(${NAMED_FOR_CLASSES}) > Literal.init[value=${LOWERCASE_WORDS}]`,
          message: EXPORTED_CLASS_STRING_MESSAGE,
        },
        {
          selector: `${EXPORTED_CONST}:not(${NAMED_FOR_CLASSES}) > CallExpression.init[callee.name=/^(cn|cva)$/]`,
          message: EXPORTED_CLASS_STRING_MESSAGE,
        },
        {
          selector: 'ExportNamedDeclaration > FunctionDeclaration[id.name=/Class(es|Name)?$/]',
          message: EXPORTED_CLASS_STRING_MESSAGE,
        },
      ],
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
