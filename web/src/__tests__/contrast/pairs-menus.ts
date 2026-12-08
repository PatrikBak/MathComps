import { dimmed, MENU, on, over, type Pair, SOLID } from './surfaces'

/** Every colour drawn on a menu, a popover, a tooltip or another solid panel. */
export const MENU_PAIRS: readonly Pair[] = [
  ...dimmed(MENU, 'text', 0.85, {
    'text-foreground': 'OptionItem, TreeNodeRow',
    'text-muted-foreground': 'OptionItem, TreeNodeRow',
  }),
  ...dimmed(over(MENU, 'bg-hover'), 'text', 0.85, {
    'text-foreground': 'OptionItem, TreeNodeRow',
    'text-muted-foreground': 'OptionItem, TreeNodeRow',
  }),
  ...on(MENU, 'text', {
    'text-foreground': 'DropdownMenu, HostedCompetitionSeason',
    'text-muted': 'NewListInput, RatingBreakdown',
    'text-muted-foreground': 'HandoutActions',
    'text-brand-light': 'UserListMenuItems, FilterBarOverflowMenu',
    'text-success-light': 'FilterBarActions, ProblemCardActions',
    'text-warning-light': 'FilterBarActions',
    'text-error-light': 'ProblemCardActions, ProposalActionsMenu',
    'text-focus-light': 'FilterSearchBox',
  }),
  ...on(MENU, 'icon', {
    'text-muted': 'HelpTooltip, FilterBarOverflowMenu',
    'text-focus-light': 'ProblemCardActions',
  }),
  ...on(MENU, 'edge', {
    'border-faint': 'FacetSearchRow',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(MENU, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'CategoryMarks',
  }),
  ...on(over(MENU, 'bg-brand/tint'), 'text', {
    'text-foreground': 'LanguageSwitcher',
    'text-brand-light': 'LanguageSwitcher',
  }),
  ...on(over(MENU, 'bg-focus/tint'), 'text', {
    'text-foreground': 'OptionItem',
  }),
  ...on(over(MENU, 'bg-hover'), 'text', {
    'text-foreground': 'DropdownMenu, Popover',
  }),
  ...on(over(MENU, 'bg-wash'), 'edge', {
    'border-muted': 'OptionItem, FilterSearchBox',
  }),
  ...dimmed(over(MENU, 'bg-hover', 'bg-wash'), 'edge', 0.85, {
    'border-muted': 'OptionItem, TreeNodeRow',
  }),
  ...on(over(MENU, 'bg-info/tint'), 'icon', {
    'text-info-light': 'UserMenuItem',
  }),
  ...on(over(MENU, 'bg-raised'), 'text', {
    'text-foreground': 'LanguageSwitcher',
  }),
  ...on(over(MENU, 'bg-surface'), 'text', {
    'text-foreground': 'globals',
  }),
  ...on(over(MENU, 'bg-wash'), 'text', {
    'text-muted': 'ScoreBar',
  }),
  ...on(over(MENU, 'bg-wash-strong'), 'text', {
    'text-muted': 'SlotGrid, ScoreBar',
    'text-foreground': 'SlotGrid, ScoreBar',
    'text-muted-foreground': 'Kbd, FilterSearchBox',
  }),
  ...on(over(MENU, 'bg-hover', 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'ScoreBar',
  }),
  ...dimmed(SOLID, 'text', 0.85, {
    'text-foreground': 'OptionItem, TreeNodeRow',
    'text-muted-foreground': 'OptionItem, TreeNodeRow',
  }),
  ...dimmed(over(SOLID, 'bg-hover'), 'text', 0.85, {
    'text-foreground': 'OptionItem, TreeNodeRow',
    'text-muted-foreground': 'OptionItem, TreeNodeRow',
  }),
  ...on(SOLID, 'text', {
    'text-foreground': 'DefensePhotoButton, DefenseHistoryMenu',
    'text-muted': 'DefenseHistoryMenu, CommentItem',
    'text-muted-foreground': 'CommentItem',
    'text-brand-light': 'CommentItem, CommentSection',
    'text-link': 'CommentItem',
    'text-focus-light': 'CommentItem',
    'text-error-light': 'CommentSection',
  }),
  ...on(SOLID, 'icon', {
    'text-muted-foreground': 'Select',
    'text-focus': 'CommentItem',
  }),
  ...on(SOLID, 'edge', {
    'border-faint': 'UsernameForm, RichMathEditorFrame',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(SOLID, 'bg-brand/tint'), 'text', {
    'text-muted': 'DefenseHistoryMenu',
    'text-foreground': 'DefenseHistoryMenu',
  }),
  ...on(over(SOLID, 'bg-error/tint'), 'text', {
    'text-error-light': 'DefenseHistoryMenu',
  }),
  ...on(over(SOLID, 'bg-focus/tint'), 'text', {
    'text-foreground': 'OptionItem',
  }),
  ...on(over(SOLID, 'bg-hover'), 'text', {
    'text-foreground': 'ManageListsModal',
    'text-error-light': 'ManageListsModal',
  }),
  ...on(over(SOLID, 'bg-raised'), 'text', {
    'text-foreground': 'UsernameForm',
    'text-muted': 'UsernameForm',
  }),
  ...on(over(SOLID, 'bg-wash'), 'text', {
    'text-foreground': 'CommentSection',
  }),
  ...on(over(SOLID, 'bg-wash'), 'edge', {
    'border-muted': 'OptionItem, FilterSearchBox',
  }),
  ...dimmed(over(SOLID, 'bg-hover', 'bg-wash'), 'edge', 0.85, {
    'border-muted': 'OptionItem, TreeNodeRow',
  }),
  ...on(over(SOLID, 'bg-wash-strong'), 'text', {
    'text-foreground': 'SegmentedSwitch',
  }),
]
