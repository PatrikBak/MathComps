import { attention } from 'micromark-core-commonmark'
import type {
  Code,
  Construct,
  Effects,
  Extension,
  State,
  Token,
  TokenizeContext,
} from 'micromark-util-types'
import type { Processor } from 'unified'

/**
 * The character code of `*`.
 */
const ASTERISK = 0x2a

/**
 * The character code of `_`.
 */
const UNDERSCORE = 0x5f

/**
 * What an operand ends in: a letter, a digit, a closing bracket of any kind, a factorial or percent sign, or the
 * closing `$` of a formula. A quote or a table pipe ends none, since a phrase can open right after either.
 */
const OPERAND_END = /[\p{L}\p{N})\]}!%$]/u

/**
 * What an operand starts with: a letter, a digit, an opening bracket of any kind, a root sign, or the opening `$`
 * of a formula. A quote or a table pipe starts none, since a phrase can close right before either.
 */
const OPERAND_START = /[\p{L}\p{N}([{√$]/u

/**
 * Whether a character ends an operand.
 *
 * @param code - The character to test.
 * @returns Whether it is the last character of an operand.
 */
function endsOperand(code: Code): boolean {
  // Only a positive code is a character, so the end of the text and a line ending end no operand
  return code !== null && code > 0 && OPERAND_END.test(String.fromCodePoint(code))
}

/**
 * Whether a character starts an operand.
 *
 * @param code - The character to test.
 * @returns Whether it is the first character of an operand.
 */
function startsOperand(code: Code): boolean {
  // Only a positive code is a character, so the end of the text and a line ending start no operand
  return code !== null && code > 0 && OPERAND_START.test(String.fromCodePoint(code))
}

/**
 * Reads one run of `*` or `_` as CommonMark does, then takes from it the right to start emphasis when it stands
 * between two operands, where it is a product or a power. It can still end emphasis that started at a gap or a
 * bracket, so a phrase may end inside a word.
 *
 * @param this - The tokenizer's context.
 * @param effects - How the tokenizer records what it reads.
 * @param ok - The state to carry on in once the run is read.
 * @param nok - The state to carry on in when there is no run.
 * @returns The state which starts the run.
 */
function tokenizeEmphasisRun(
  this: TokenizeContext,
  effects: Effects,
  ok: State,
  nok: State
): State {
  // The character before the run
  const before = this.previous

  // The run, once CommonMark's reading has left it
  let run: Token | undefined

  // The effects CommonMark reads the run with, keeping hold of the run it leaves
  const keepingRun: Effects = {
    ...effects,
    exit(type) {
      // The run, left
      const token = effects.exit(type)
      run = token

      // The same token CommonMark's reading gets back
      return token
    },
  }

  /**
   * Carries on from the character after the run, once CommonMark has marked whether the run may open or close
   * emphasis.
   *
   * @param code - The character after the run.
   * @returns The state the text goes on in.
   */
  function afterRun(code: Code): State | undefined {
    // A run between two operands multiplies them, so it cannot start emphasis
    if (run !== undefined && endsOperand(before) && startsOperand(code)) {
      run._open = false
    }

    // The text goes on from the character after the run
    return ok(code)
  }

  // CommonMark's reading of the run, which hands over to the function above
  return attention.tokenize.call(this, keepingRun, afterRun, nok)
}

/**
 * CommonMark's emphasis syntax, with a run between two operands unable to start emphasis. It is tried after any
 * other syntax starting at `*` or `_`, such as an email address starting with underscores.
 */
const OPERAND_AWARE_EMPHASIS: Construct = {
  name: 'operandAwareEmphasis',
  add: 'after',
  tokenize: tokenizeEmphasisRun,
  resolveAll: attention.resolveAll,
}

/**
 * The parser extension putting {@link OPERAND_AWARE_EMPHASIS} in place of CommonMark's emphasis.
 */
const OPERAND_AWARE_EMPHASIS_EXTENSION: Extension = {
  disable: { null: ['attention'] },
  text: { [ASTERISK]: OPERAND_AWARE_EMPHASIS, [UNDERSCORE]: OPERAND_AWARE_EMPHASIS },
}

/**
 * Remark plugin which keeps `*` and `_` written between two operands as typed. CommonMark reads a mark glued to a
 * number as emphasis, so `2^4*3^2*5^2` comes out with its middle in italics. Here a run squeezed between operands
 * starts no emphasis, while `*word*`, `**phrase**` and `(*word*)` stay emphasis.
 *
 * @this The unified processor the parser is being set up on.
 */
export function remarkOperandAwareEmphasis(this: Processor): void {
  // The syntax extensions the parser reads, started if none was added yet
  const data = this.data()
  data.micromarkExtensions ??= []

  // This syntax, in place of CommonMark's emphasis
  data.micromarkExtensions.push(OPERAND_AWARE_EMPHASIS_EXTENSION)
}
