import type { Page } from '@playwright/test'

import { isFailureCategory } from '@/components/features/defense/model/defense-feedback-options'
import type {
  DefenseReportCategory,
  TurnReportCategories,
} from '@/components/features/defense/model/defense-types'
import type { AppErrorCode } from '@/lib/api/api-error-codes'

import { BACKEND_ORIGIN } from './backend-routes'
import { type FakeState, heldSessionOf } from './hosted-backend-memory'

/**
 * The path of one reply's report, capturing the conversation and the reply.
 */
const REPORT_PATH = /\/sessions\/([^/]+)\/turns\/([^/]+)\/report$/

/**
 * What putting a report on a reply sends.
 */
type ReportRequestBody = {
  /** Praise alone, or every way the reply went wrong. */
  categories: DefenseReportCategory[]
  /** The student's own account; empty when they gave none. */
  comment: string
}

/**
 * Reads whether a report says something the backend takes: at least one category, and praise only on its own.
 *
 * @param categories - What the report names.
 *
 * @returns Whether the backend takes it.
 */
function isTakenReport(
  categories: readonly DefenseReportCategory[]
): categories is TurnReportCategories {
  // Praise beside a failure is no report at all, and neither is one naming nothing
  return categories.length > 0 && (categories.every(isFailureCategory) || categories.length === 1)
}

/**
 * Stands in for what a student says about one examiner reply: putting a report on it, which replaces whatever it
 * carried, and taking the report back off. Kept on the conversation in the fake's memory, so a reload reads back
 * what the student said.
 *
 * @param page - The page to intercept requests on.
 * @param state - What the page's backend holds.
 */
export async function installTurnReports(page: Page, state: FakeState): Promise<void> {
  await page.route(`${BACKEND_ORIGIN}/defense/sessions/*/turns/*/report`, async (route) => {
    // The conversation and the reply, named in the path
    const [, sessionId = '', turnId = ''] =
      REPORT_PATH.exec(new URL(route.request().url()).pathname) ?? []

    // Wherever the conversation is being held
    const session = heldSessionOf(state, sessionId)

    // One nobody can find is refused the way the backend refuses it
    if (session === undefined) {
      // Answered as a conversation that is not there
      await route.fulfill({
        status: 404,
        contentType: 'application/json',
        body: JSON.stringify({ errorCode: 'DefenseSessionNotFound' satisfies AppErrorCode }),
      })

      // Nothing to report on
      return
    }

    // Whatever the reply carried, which either call replaces
    const others = session.reports.filter((report) => report.turnId !== turnId)

    // Taking the report back, which leaves the reply carrying nothing
    if (route.request().method() === 'DELETE') {
      // Off the conversation
      session.reports = others

      // Answered with nothing, the way the backend answers a withdrawal
      await route.fulfill({ status: 204, body: '' })

      // Done
      return
    }

    // What the student now says about the reply
    const { categories, comment } = route.request().postDataJSON() as ReportRequestBody

    // A report mixing praise with a failure, or naming nothing, is one the backend refuses
    if (!isTakenReport(categories)) {
      // Answered as a report that says nothing the contract can take
      await route.fulfill({
        status: 400,
        contentType: 'application/json',
        body: JSON.stringify({ errorCode: 'DefenseFeedbackValue' satisfies AppErrorCode }),
      })

      // Nothing was recorded
      return
    }

    // On the conversation, in place of whatever the reply carried
    session.reports = [...others, { turnId, categories, comment: comment || null }]

    // Answered with nothing, the way the backend answers a report
    await route.fulfill({ status: 204, body: '' })
  })
}
