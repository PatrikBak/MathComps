import { CARD, dimmed, on, over, type Pair, PANEL } from './surfaces'

/** Every colour drawn on a panel or a card washed over the page. */
export const PANEL_PAIRS: readonly Pair[] = [
  ...dimmed(PANEL, 'text', 0.85, {
    'text-foreground': 'ProblemCard, PoolView',
    'text-muted-foreground': 'ProblemCard',
    'text-muted': 'ProblemAuthorCredit, PoolView',
    'text-success-light': 'ProblemCardActions',
  }),
  ...dimmed(PANEL, 'icon', 0.85, {
    'text-focus-light': 'CountBadge',
    'text-error-light': 'CountBadge',
  }),
  ...on(PANEL, 'text', {
    'text-foreground': 'HostedCompetitionGroupPanel, ProblemRow',
    'text-muted-foreground': 'HostedCompetitionGroupPanel',
    'text-muted': 'HostedCompetitionGroupPanel, CompetitionProblemPanel',
    'text-brand-light': 'HostedCompetitionGroupPanel, MathildaWordmark',
    'text-link': 'HostedCompetitionGroupPanel, CompetitionProblemPanel',
    'text-focus-light': 'CollapsibleChipGroup',
    'text-news-archive-mid': 'NewsCategoryBadge',
    'text-news-handouts-mid': 'NewsCategoryBadge',
    'text-news-competitions-mid': 'NewsCategoryBadge',
    'text-news-development-mid': 'NewsCategoryBadge',
    'text-news-misc-mid': 'NewsCategoryBadge',
  }),
  ...on(PANEL, 'large', {
    'text-foreground': 'HomeSection, NewsCard',
  }),
  ...on(PANEL, 'icon', {
    'text-success-light': 'GradingGrid, GradeCell',
    'text-faint': 'ProblemSourceTrail',
    'text-muted': 'SearchFilters',
    'text-error-light': 'ProblemCardActions',
    'text-focus-light': 'ProblemCardActions, ActiveFilterBar',
    'text-muted-foreground': 'FacetHeader, FacetControl',
  }),
  ...on(PANEL, 'edge', {
    'border-faint': 'ProblemSelfAssessmentNote, FilterSearchBox',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(PANEL, 'bg-background'), 'text', {
    'text-foreground': 'WaitingChangeButton, GradingBoard',
  }),
  ...on(over(PANEL, 'bg-brand/fill-strong'), 'text', {
    'text-brand-foreground': 'ProblemCard',
    'text-foreground': 'ProblemTagLine',
  }),
  ...dimmed(over(PANEL, 'bg-brand/fill-strong'), 'text', 0.85, {
    'text-foreground': 'ProblemTagLine',
  }),
  ...on(over(PANEL, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'ProblemSelfAssessmentNote',
    'text-foreground': 'ProblemTagLine',
  }),
  ...dimmed(over(PANEL, 'bg-brand/fill'), 'text', 0.85, {
    'text-foreground': 'ProblemTagLine',
  }),
  ...on(over(PANEL, 'bg-brand/tint'), 'text', {
    'text-brand-light': 'ProblemRow, CompetitionProblemResult',
    'text-foreground': 'BoardPanel',
    'text-muted': 'BoardPanel',
    'text-muted-foreground': 'GuideFilterSummary',
  }),
  ...on(over(PANEL, 'bg-brand/tint-strong'), 'text', {
    'text-foreground': 'GuideFilterSummary',
  }),
  ...on(over(PANEL, 'bg-card'), 'text', {
    'text-muted': 'Button, EmptyState',
  }),
  ...dimmed(over(PANEL, 'bg-error-solid'), 'text', 0.85, {
    'text-error-foreground': 'CountBadge',
  }),
  ...dimmed(over(PANEL, 'bg-focus-solid'), 'text', 0.85, {
    'text-focus-foreground': 'CountBadge',
  }),
  ...on(over(PANEL, 'bg-error/tint'), 'text', {
    'text-error-light': 'ProblemSelfAssessmentNote',
  }),
  ...on(over(PANEL, 'bg-focus/fill'), 'text', {
    'text-focus-foreground': 'Chip',
    'text-foreground': 'FacetControl',
  }),
  ...on(over(PANEL, 'bg-focus/fill-strong'), 'text', {
    'text-focus-foreground': 'Chip',
  }),
  ...dimmed(over(PANEL, 'bg-focus/tint'), 'text', 0.85, {
    'text-focus-tint': 'Chip',
  }),
  ...on(over(PANEL, 'bg-focus/tint'), 'text', {
    'text-muted-foreground': 'GradeCell',
    'text-foreground': 'GradeCell',
    'text-focus-tint': 'Chip, CollapsibleChipGroup',
  }),
  ...on(over(PANEL, 'bg-focus/tint'), 'icon', {
    'text-focus-light': 'GradeCell',
  }),
  ...on(over(PANEL, 'bg-focus/tint-strong'), 'text', {
    'text-focus-tint': 'Chip',
  }),
  ...on(over(PANEL, 'bg-hover'), 'text', {
    'text-foreground': 'HostedCompetitionGroupPanel, ProblemSelfAssessmentNote',
    'text-muted-foreground': 'FilterBarOverflowMenu',
    'text-link': 'RatingsTable',
  }),
  ...on(over(PANEL, 'bg-hover'), 'icon', {
    'text-warning-light': 'FilterSearchBox',
  }),
  ...on(over(PANEL, 'bg-raised'), 'text', {
    'text-foreground': 'ProblemSelfAssessmentNote',
    'text-muted': 'UsernameForm',
    'text-muted-foreground': 'Button',
  }),
  ...dimmed(over(PANEL, 'bg-warning/tint'), 'text', 0.85, {
    'text-warning-light': 'ProposalFiling',
  }),
  ...on(over(PANEL, 'bg-warning/tint'), 'text', {
    'text-warning-light': 'ProposalFiling, BoardPanel',
  }),
  ...dimmed(over(PANEL, 'bg-wash'), 'text', 0.85, {
    'text-muted-foreground': 'ProposalFiling',
    'text-foreground': 'ProposalFiling',
  }),
  ...on(over(PANEL, 'bg-wash'), 'text', {
    'text-muted': 'GradeCell',
    'text-muted-foreground': 'FinalizeCell',
    'text-brand-light': 'RichMathEditorRenderer',
  }),
  ...on(over(PANEL, 'bg-wash'), 'icon', {
    'text-muted': 'ProblemCard',
  }),
  ...on(over(PANEL, 'bg-wash'), 'edge', {
    'border-muted': 'FilterSearchBox',
  }),
  ...on(over(PANEL, 'bg-wash-strong'), 'text', {
    'text-foreground': 'FinalizeCell, TableOfContents',
    'text-brand-light': 'NewsCard',
    'text-muted-foreground': 'TableOfContents',
  }),
  ...on(over(PANEL, 'bg-brand/fill', 'bg-brand/fill'), 'text', {
    'text-foreground': 'ProblemTagLine',
  }),
  ...dimmed(over(PANEL, 'bg-brand/fill', 'bg-brand/fill'), 'text', 0.85, {
    'text-foreground': 'ProblemTagLine',
  }),
  ...on(over(PANEL, 'bg-brand/fill-strong', 'bg-brand/fill'), 'text', {
    'text-foreground': 'ProblemTagLine',
  }),
  ...dimmed(over(PANEL, 'bg-brand/fill-strong', 'bg-brand/fill'), 'text', 0.85, {
    'text-foreground': 'ProblemTagLine',
  }),
  ...on(over(PANEL, 'bg-brand/tint', 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'BoardPanel',
  }),
  ...on(over(PANEL, 'bg-hover', 'bg-hover'), 'text', {
    'text-foreground': 'RatingsTable',
  }),
  ...on(CARD, 'text', {
    'text-muted': 'AuthFormHeader, AuthHubScreen',
    'text-muted-foreground': 'AuthFormInputField, AuthForm',
    'text-error-light': 'AuthFormInputField',
    'text-link': 'AuthFormActions',
    'text-foreground': 'DefenseChatTrigger, HandoutDetail',
    'text-brand-light': 'MathildaWordmark, DefenseChatTrigger',
    'text-accent-amber-mid': 'guide-card-adapters',
    'text-accent-cyan-mid': 'guide-card-adapters',
    'text-accent-emerald-mid': 'guide-card-adapters',
    'text-accent-purple-mid': 'guide-card-adapters',
    'text-accent-rose-mid': 'guide-card-adapters',
    'text-accent-sky-mid': 'guide-card-adapters',
    'text-theorem-light': 'DisclosurePanel',
    'text-exercise-light': 'DisclosurePanel',
    'text-example-light': 'DisclosurePanel',
    'text-problem-light': 'DisclosurePanel',
    'text-definition-light': 'DisclosurePanel',
    'text-hint-light': 'DisclosurePanel',
    'text-answer-light': 'DisclosurePanel',
  }),
  ...on(CARD, 'large', {
    'text-foreground': 'ProfilePageContent',
  }),
  ...on(CARD, 'icon', {
    'text-muted': 'ProfilePageContent, GuideCard',
  }),
  ...on(CARD, 'edge', {
    'border-faint': 'AuthFormInputField',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(CARD, 'bg-accent-blue/tint'), 'text', {
    'text-muted-foreground': 'AuthFormFields',
  }),
  ...on(over(CARD, 'bg-accent-blue/tint'), 'icon', {
    'text-accent-blue-mid': 'AuthFormFields, IconAccentCard',
  }),
  ...on(over(CARD, 'bg-accent-amber/tint'), 'icon', {
    'text-accent-amber-mid': 'IconAccentCard',
  }),
  ...on(over(CARD, 'bg-accent-cyan/tint'), 'icon', {
    'text-accent-cyan-mid': 'IconAccentCard',
  }),
  ...on(over(CARD, 'bg-accent-emerald/tint'), 'icon', {
    'text-accent-emerald-mid': 'IconAccentCard',
  }),
  ...on(over(CARD, 'bg-accent-purple/tint'), 'icon', {
    'text-accent-purple-mid': 'IconAccentCard',
  }),
  ...on(over(CARD, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'AuthFormActions, AuthHubScreen',
  }),
  ...on(over(CARD, 'bg-card'), 'text', {
    'text-muted': 'AuthFormActions',
  }),
  ...on(over(CARD, 'bg-error/tint'), 'text', {
    'text-error-light': 'AuthMessage',
  }),
  ...on(over(CARD, 'bg-hover'), 'text', {
    'text-foreground': 'AuthHubScreen, CopyLinkButton',
    'text-theorem-light': 'DisclosurePanel',
    'text-exercise-light': 'DisclosurePanel',
    'text-example-light': 'DisclosurePanel',
    'text-problem-light': 'DisclosurePanel',
    'text-definition-light': 'DisclosurePanel',
    'text-hint-light': 'DisclosurePanel',
    'text-answer-light': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-panel'), 'text', {
    'text-muted': 'ProfilePageContent',
  }),
  ...on(over(CARD, 'bg-raised'), 'text', {
    'text-foreground': 'AuthFormInputField',
    'text-muted': 'AuthFormInputField',
    'text-muted-foreground': 'AuthFormActions',
    'text-accent-amber-mid': 'guide-card-adapters',
    'text-accent-cyan-mid': 'guide-card-adapters',
    'text-accent-emerald-mid': 'guide-card-adapters',
    'text-accent-purple-mid': 'guide-card-adapters',
    'text-accent-rose-mid': 'guide-card-adapters',
    'text-accent-sky-mid': 'guide-card-adapters',
  }),
  ...on(over(CARD, 'bg-raised'), 'icon', {
    'text-muted': 'AuthFormInputField',
    'text-muted-foreground': 'ProfilePageContent',
  }),
  ...on(over(CARD, 'bg-success/tint'), 'text', {
    'text-success-light': 'AuthMessage',
  }),
  ...on(over(CARD, 'bg-wash-strong'), 'text', {
    'text-brand-light': 'guide-rich-description',
  }),
  ...on(over(CARD, 'bg-theorem/tint'), 'text', {
    'text-theorem-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-theorem/tint'), 'text', {
    'text-theorem-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-exercise/tint'), 'text', {
    'text-exercise-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-exercise/tint'), 'text', {
    'text-exercise-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-example/tint'), 'text', {
    'text-example-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-example/tint'), 'text', {
    'text-example-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-problem/tint'), 'text', {
    'text-problem-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-problem/tint'), 'text', {
    'text-problem-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-definition/tint'), 'text', {
    'text-definition-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-definition/tint'), 'text', {
    'text-definition-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hint/tint'), 'text', {
    'text-hint-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-hint/tint'), 'text', {
    'text-hint-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-answer/tint'), 'text', {
    'text-answer-pale': 'DisclosurePanel',
  }),
  ...on(over(CARD, 'bg-hover', 'bg-answer/tint'), 'text', {
    'text-answer-pale': 'DisclosurePanel',
  }),
  ...dimmed(CARD, 'icon', 0.7, {
    'text-theorem-light': 'DisclosurePanel',
    'text-exercise-light': 'DisclosurePanel',
    'text-example-light': 'DisclosurePanel',
    'text-problem-light': 'DisclosurePanel',
    'text-definition-light': 'DisclosurePanel',
    'text-hint-light': 'DisclosurePanel',
    'text-answer-light': 'DisclosurePanel',
  }),
  ...dimmed(over(CARD, 'bg-hover'), 'icon', 0.7, {
    'text-theorem-light': 'DisclosurePanel',
    'text-exercise-light': 'DisclosurePanel',
    'text-example-light': 'DisclosurePanel',
    'text-problem-light': 'DisclosurePanel',
    'text-definition-light': 'DisclosurePanel',
    'text-hint-light': 'DisclosurePanel',
    'text-answer-light': 'DisclosurePanel',
  }),
]
