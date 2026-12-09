import { BAR, on, over, PAGE, type Pair } from './surfaces'

/** Every colour drawn on the page itself, and on a bar in its colour. */
export const PAGE_PAIRS: readonly Pair[] = [
  ...on(PAGE, 'text', {
    'text-muted': 'RulesList, GradingBoard',
    'text-muted-foreground': 'DefenseReviewQueue, FacetControl',
    'text-foreground': 'Tabs, HostedCompetitionSeason',
    'text-link': 'HeaderDisclosure',
    'text-brand-light': 'Tabs, HostedCompetitionSeason',
    'text-problem-light': 'DefenseTargetLabel, PhotoHandoffPage',
    'text-theorem-light': 'HandoutProblemRefLabel, PhotoHandoffPage',
    'text-exercise-light': 'HandoutProblemRefLabel, PhotoHandoffPage',
    'text-example-light': 'HandoutProblemRefLabel, PhotoHandoffPage',
    'text-definition-light': 'HandoutProblemRefLabel, PhotoHandoffPage',
    'text-accent-blue-mid': 'OlympiadPage',
    'text-accent-amber-mid': 'OlympiadPage',
    'text-error-light': 'CommentSection, UsernameForm',
    'text-focus-light': 'CommentItem',
    'text-toc': 'MobileTableOfContents',
    'text-link-hover': 'ProseLink, Button',
  }),
  ...on(PAGE, 'large', {
    'text-foreground': 'CompetitionArea, DefenseReviewQueue',
    'text-muted-foreground': 'ArticleSection',
    'text-muted': 'ArticleSection',
  }),
  ...on(PAGE, 'icon', {
    'text-error-light': 'DefensePhotoTrouble, PhotoHandoffPage',
    'text-brand-light': 'BeatLabel, HandoutBrowser',
    'text-muted': 'page, Tabs',
    'text-faint': 'RulesList, SortHeader',
  }),
  ...on(PAGE, 'edge', {
    'border-faint': 'PoolTools, RichMathEditorFrame',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(PAGE, 'bg-accent-amber/wash'), 'text', {
    'text-muted-foreground': 'TipBox',
    'text-accent-amber-mid': 'OlympiadPage',
  }),
  ...on(over(PAGE, 'bg-accent-amber/wash'), 'icon', {
    'text-accent-amber-mid': 'TipBox',
    'text-muted': 'BulletList',
  }),
  ...on(over(PAGE, 'bg-accent-blue/tint'), 'text', {
    'text-foreground': 'OlympiadPage',
    'text-muted': 'OlympiadPage',
  }),
  ...on(over(PAGE, 'bg-accent-blue/wash'), 'text', {
    'text-accent-blue-mid': 'OlympiadPage',
    'text-muted-foreground': 'BulletList',
  }),
  ...on(over(PAGE, 'bg-accent-blue/wash'), 'icon', {
    'text-muted': 'BulletList',
  }),
  ...on(over(PAGE, 'bg-accent-red/tint'), 'text', {
    'text-foreground': 'OlympiadPage',
    'text-muted': 'OlympiadPage',
  }),
  ...on(over(PAGE, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'GradingBoard, not-found',
    'text-muted-foreground': 'GradingBoard',
  }),
  ...on(over(PAGE, 'bg-brand/fill-strong'), 'text', {
    'text-brand-foreground': 'not-found',
  }),
  ...on(over(PAGE, 'bg-brand/tint'), 'text', {
    'text-foreground': 'EntryGate',
    'text-link': 'EntryGate, CompetitionArea',
    'text-muted': 'GuideDeck',
    'text-brand-light': 'RichMathEditorToolbarButton, RichMathEditorInputArea',
  }),
  ...on(over(PAGE, 'bg-brand/tint'), 'icon', {
    'text-muted': 'EntryGate',
  }),
  ...on(over(PAGE, 'bg-brand/tint-strong'), 'text', {
    'text-brand-light': 'RichMathEditorToolbarButton',
  }),
  ...on(over(PAGE, 'bg-brand/wash'), 'text', {
    'text-foreground': 'HostedCompetitionGroupPanel',
    'text-muted-foreground': 'HostedCompetitionGroupPanel',
    'text-muted': 'HostedCompetitionGroupPanel',
    'text-brand-light': 'HostedCompetitionGroupPanel',
    'text-link': 'HostedCompetitionGroupPanel',
  }),
  ...on(over(PAGE, 'bg-error-solid'), 'text', {
    'text-error-foreground': 'CountBadge',
  }),
  ...on(over(PAGE, 'bg-focus'), 'text', {
    'text-focus-foreground': 'CommentItem',
  }),
  ...on(over(PAGE, 'bg-focus-solid'), 'text', {
    'text-focus-foreground': 'CountBadge',
  }),
  ...on(over(PAGE, 'bg-focus/fill'), 'text', {
    'text-focus-foreground': 'MobileTableOfContents',
    'text-foreground': 'FacetControl',
  }),
  ...on(over(PAGE, 'bg-hover'), 'text', {
    'text-foreground': 'HostedCompetitionSeason, DefensePhotoButton',
    'text-toc': 'MobileTableOfContents',
  }),
  ...on(over(PAGE, 'bg-hover'), 'large', {
    'text-brand-light': 'IndexEntry',
  }),
  ...on(over(PAGE, 'bg-info/wash'), 'text', {
    'text-foreground': 'PracticeBar',
    'text-muted-foreground': 'PracticeBar',
    'text-muted': 'HostedCompetitionGroupPanel, PracticeBar',
    'text-brand-light': 'HostedCompetitionGroupPanel, PracticeBar',
    'text-link': 'HostedCompetitionGroupPanel, PracticeBar',
  }),
  ...on(over(PAGE, 'bg-raised'), 'icon', {
    'text-brand-light': 'GuideCard',
    'text-link': 'GuideCard',
    'text-muted': 'PoolTools',
  }),
  ...on(over(PAGE, 'bg-raised'), 'text', {
    'text-muted-foreground': 'GuideCard, Button',
    'text-brand-light': 'HandoutRow',
    'text-muted': 'HandoutRow, UsernameForm',
    'text-foreground': 'PoolTools',
  }),
  ...on(over(PAGE, 'bg-wash'), 'text', {
    'text-muted': 'DisclosureNote, CompetitionArea',
    'text-link': 'ProseLink, HostedCompetitionsBoard',
    'text-foreground': 'CompetitionClock, CompetitionStandingStrip',
    'text-warning-light': 'CompetitionClock',
    'text-error-light': 'CompetitionClock',
    'text-problem-light': 'DefenseTargetLabel, DefenseReviewCard',
    'text-theorem-light': 'DefenseReviewCard',
    'text-exercise-light': 'DefenseReviewCard',
    'text-example-light': 'DefenseReviewCard',
    'text-definition-light': 'DefenseReviewCard',
    'text-muted-foreground': 'DefenseReviewCard',
  }),
  ...on(over(PAGE, 'bg-wash'), 'icon', {
    'text-muted': 'DisclosureNote',
    'text-warning-light': 'DefenseReviewCard',
    'text-muted-foreground': 'HandoutDetail, ActionPill',
  }),
  ...on(over(PAGE, 'bg-wash-strong'), 'text', {
    'text-muted-foreground': 'Kbd, DefenseReviewQueue',
    'text-foreground': 'SegmentedSwitch',
    'text-muted': 'DefenseReviewCard',
  }),
  ...on(over(PAGE, 'bg-brand/wash', 'bg-hover'), 'text', {
    'text-foreground': 'HostedCompetitionGroupPanel',
  }),
  ...on(over(PAGE, 'bg-wash', 'bg-wash-strong'), 'text', {
    'text-foreground': 'DefenseReviewCard',
  }),
  ...on(BAR, 'text', {
    'text-muted-foreground': 'WaitingBanner',
    'text-muted': 'WaitingBanner',
    'text-foreground': 'LanguageSwitcher, UserMenu',
    'text-brand-mid': 'MathCompsLogo',
  }),
  ...on(BAR, 'icon', {
    'text-muted': 'LanguageSwitcher, UserMenu',
  }),
  ...on(over(BAR, 'bg-accent-indigo/tint'), 'text', {
    'text-foreground': 'LanguageSwitcher',
  }),
  ...on(over(BAR, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'WaitingBanner',
  }),
  ...on(over(BAR, 'bg-focus/tint'), 'text', {
    'text-foreground': 'UserMenu',
  }),
  ...on(over(BAR, 'bg-hover'), 'icon', {
    'text-foreground': 'Header, Button',
  }),
  ...on(over(PAGE, 'bg-news-archive/tint'), 'text', {
    'text-news-archive-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-archive/tint-strong'), 'text', {
    'text-news-archive-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-handouts/tint'), 'text', {
    'text-news-handouts-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-handouts/tint-strong'), 'text', {
    'text-news-handouts-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-competitions/tint'), 'text', {
    'text-news-competitions-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-competitions/tint-strong'), 'text', {
    'text-news-competitions-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-development/tint'), 'text', {
    'text-news-development-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-development/tint-strong'), 'text', {
    'text-news-development-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-misc/tint'), 'text', {
    'text-news-misc-mid': 'NewsTimeline',
  }),
  ...on(over(PAGE, 'bg-news-misc/tint-strong'), 'text', {
    'text-news-misc-mid': 'NewsTimeline',
  }),
]
