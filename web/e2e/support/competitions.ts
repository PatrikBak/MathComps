import type { Locator, Page } from '@playwright/test'
import { createTranslator } from 'next-intl'

import { ROUND_ATTRIBUTE } from '@/components/features/hosted-competitions/constants/round-list-attributes'
import { ROUTES } from '@/i18n/i18n'

import messages from '../../messages/en.json'
import { LIMITS } from './hosted-backend-content'
import { MATHCOMPS_ORGANIZATION_SLUG } from './selection-writes'
import { expect, SETTLE_TIMEOUT_MS } from './test'

// The copy the assertions match on, taken from the app's own English messages: each assertion means that a
// particular message is on screen, not that a particular sentence is

/** The copy every failure code resolves to, whichever call earned it. */
export const apiErrorsCopy = messages.apiErrors

/** The copy the competitions surface reads under. */
export const areaCopy = messages.competitions

/** The copy every prompt for an account reads under, whichever surface raises it. */
export const authCopy = messages.auth

/** The copy the defense chat reads under. */
export const chatCopy = messages.defense

/** A function which fills the copy the photos of handwritten work read under, the way the page does. */
export const photosText = createTranslator({ locale: 'en', messages, namespace: 'defense.photos' })

/** The labels every shared control reads under, whichever surface it is on. */
export const actionsCopy = messages.ui.actions

/** The chrome every modal carries, whatever it is holding. */
export const modalCopy = messages.ui.modal

/** The labels the rich editor's own controls read under, on whichever surface it is embedded. */
export const editorCopy = messages.ui.editor

/** A function which fills the rich editor's copy, the way the page does. */
const editorText = createTranslator({ locale: 'en', messages, namespace: 'ui.editor' })

/**
 * The competitions list in English, which is the canonical locale and so carries no route translation.
 */
export const LIST_PATH = `/en${ROUTES.COMPETITIONS}`

/**
 * One organization's problem selection in English, which is the canonical locale and so carries no route
 * translation.
 *
 * @param organization - The organization's slug.
 *
 * @returns The path.
 */
export function selectionPath(organization: string): string {
  // The selection's route, naming the organization
  return `/en${ROUTES.ORGANIZATION_SELECTION.replace('[slug]', organization)}`
}

/**
 * MathComps' problem selection in English.
 */
export const SELECTION_PATH = selectionPath(MATHCOMPS_ORGANIZATION_SLUG)

/**
 * One competition's own area.
 *
 * @param competitionSlug - Which competition's area.
 *
 * @returns The path.
 */
export function areaPath(competitionSlug: string): string {
  // An area hangs off the list under the competition's own name
  return `${LIST_PATH}/${competitionSlug}`
}

/** How long the list gets to draw its rounds before one is looked for among them. */
const ROUNDS_TIMEOUT_MS = 15_000

/**
 * Finds one round's block in the list.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 *
 * @returns The block, which the list draws whether or not the round is open.
 */
export function roundBlockOf(page: Page, roundSlug: string): Locator {
  // The round's block, found by the slug it carries
  return page.locator(ROUND_ATTRIBUTE.selectorFor(roundSlug))
}

/**
 * Opens a round on the list: its school year picked from the menu while another one is showing, then the
 * round's own row pressed, unless the round is open already.
 *
 * The list draws the rounds of one school year, so a round in another school year is not on the page at all,
 * and a round's card is drawn only while the round is open.
 *
 * @param page - The page the list is open on.
 * @param roundSlug - The round's slug.
 */
export async function showRound(page: Page, roundSlug: string): Promise<void> {
  // The round's block
  const block = roundBlockOf(page, roundSlug)

  // The rounds, once the list has drawn them
  await expect(page.locator(ROUND_ATTRIBUTE.anySelector).first()).toBeVisible({
    timeout: ROUNDS_TIMEOUT_MS,
  })

  // The menu of school years, which the list offers once there is more than one. Its button's name carries the
  // year showing after the menu's own name
  const yearMenu = page.getByRole('button', { name: areaCopy.schoolYear })

  // Every school year on offer, none while the list holds a single one
  const years = (await yearMenu.count()) === 0 ? [] : await readSchoolYears(page, yearMenu)

  // Each year in turn, until one draws the round
  for (const year of years) {
    // The round, already drawn in the year showing
    if ((await block.count()) > 0) break

    // The menu, opened
    await yearMenu.click()

    // The year, picked from the menu
    await page.getByRole('menuitemcheckbox', { name: year, exact: true }).click()

    // Once the menu's button reads the year picked
    await expect(yearMenu).toHaveText(year)
  }

  // The round's row, the one button in its block that says whether the round is open
  const row = block.locator('button[aria-expanded]').first()

  // Pressed where the round is folded
  if ((await row.getAttribute('aria-expanded')) === 'false') {
    await row.click()
  }

  // Once the round is open, its card drawn under the row
  await expect(row).toHaveAttribute('aria-expanded', 'true')
}

/**
 * Reads the school years the list's menu offers.
 *
 * @param page - The page the list is open on.
 * @param yearMenu - The button opening the menu.
 *
 * @returns The years as the menu names them, newest first.
 */
async function readSchoolYears(page: Page, yearMenu: Locator): Promise<string[]> {
  // The menu, opened
  await yearMenu.click()

  // The years the menu lists
  const items = page.getByRole('menuitemcheckbox')

  // Once the menu has drawn its years
  await expect(items.first()).toBeVisible()

  // Every year's name
  const years = await items.allTextContents()

  // The menu, shut again
  await page.keyboard.press('Escape')

  // The years
  return years
}

/**
 * The transcript of the open conversation.
 *
 * Matched on its role as well as its name: the chat also carries a "New conversation" button, whose
 * accessible name holds the transcript's own, so a name alone resolves to both.
 *
 * @param page - The page the conversation is open on.
 *
 * @returns The transcript.
 */
export function transcriptOf(page: Page): Locator {
  // The transcript, by its role and its label
  return page.getByRole('log', { name: chatCopy.transcriptLabel })
}

/**
 * Opens the chat on a problem's most recent conversation.
 *
 * @param within - The page the chat is opened on, or the one problem on it whose conversation to open.
 */
export async function openExistingDefense(within: Page | Locator): Promise<void> {
  // The first conversation row, a problem's newest, pressed
  await within.locator('[data-defense-session-id]').first().click()
}

/**
 * Closes the open chat and waits until it is gone, so a chat opened next is a new one rather than this one
 * coming back mid-exit.
 *
 * @param page - The page the chat is open on.
 */
export async function closeChat(page: Page): Promise<void> {
  // The keyboard path, which is how a student leaves without reaching for the mouse
  await page.keyboard.press('Escape')

  // Once no dialog is left on the page
  await expect(page.getByRole('dialog')).toHaveCount(0)
}

/**
 * Waits for the open chat's composer to hold the conversation caps. Its box takes text before they are read, and
 * until then a send does nothing and a picked page is held to no cap.
 *
 * @param page - The page the chat is open on.
 */
export async function expectCapsRead(page: Page): Promise<void> {
  // The footer's count of characters against their cap
  const characterCount = page
    .getByRole('dialog')
    .getByTitle(editorText('maxCharacters', { max: LIMITS.maxCandidateChars }))

  // Up once the caps are in
  await expect(characterCount).toBeVisible({ timeout: SETTLE_TIMEOUT_MS })
}

/**
 * Sends what the open chat's composer holds from the keyboard, once a send can go. The box takes text before that,
 * and the shortcut does nothing while the caps are still being read or a reply is on its way.
 *
 * @param page - The page the chat is open on.
 */
export async function pressSend(page: Page): Promise<void> {
  // The send button
  const sendButton = page
    .getByRole('dialog')
    .getByRole('button', { name: editorCopy.submit, exact: true })

  // Lit on the same terms the shortcut sends on
  await expect(sendButton).toBeEnabled({ timeout: SETTLE_TIMEOUT_MS })

  // The keyboard path, which is how a student sends a turn without reaching for the mouse
  await page.locator('textarea').press('Meta+Enter')
}

/**
 * Writes one turn, sends it, and waits for the transcript to show it. It shows there before the backend has it, so
 * a step that needs the turn saved waits for the reply.
 *
 * @param page - The page the chat is open on.
 * @param text - What the turn says.
 */
export async function sendTurn(page: Page, text: string): Promise<void> {
  // The turn, written into the composer, the one text box on the page while the chat is open
  await page.locator('textarea').fill(text)

  // Sent
  await pressSend(page)

  // And in the transcript, which holds it before the backend does
  await expect(transcriptOf(page)).toContainText(text, { timeout: SETTLE_TIMEOUT_MS })
}
