import { DIALOG, on, over, type Pair, SHEET } from './surfaces'

/** Every colour drawn on a dialog or the phone sheet, over the scrim. */
export const DIALOG_PAIRS: readonly Pair[] = [
  ...on(SHEET, 'text', {
    'text-muted-foreground': 'MobileFilterDrawer',
    'text-muted': 'MobileFilterDrawer, FilterSearchBox',
    'text-foreground': 'FilterSearchBox',
  }),
  ...on(SHEET, 'icon', {
    'text-muted': 'SearchFilters',
  }),
  ...on(SHEET, 'edge', {
    'border-faint': 'FilterSearchBox',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(SHEET, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'MobileFilterDrawer',
  }),
  ...on(over(SHEET, 'bg-focus/fill'), 'text', {
    'text-foreground': 'FacetControl',
  }),
  ...on(over(SHEET, 'bg-hover'), 'text', {
    'text-foreground': 'ListsDropdown',
  }),
  ...on(over(SHEET, 'bg-wash'), 'text', {
    'text-warning-light': 'FilterSearchBox',
  }),
  ...on(over(SHEET, 'bg-wash'), 'icon', {
    'text-muted': 'UserInfoHeader, TopSheet',
  }),
  ...on(over(SHEET, 'bg-wash'), 'edge', {
    'border-muted': 'FilterSearchBox',
  }),
  ...on(over(SHEET, 'bg-info/tint'), 'icon', {
    'text-info-light': 'UserMenuItem',
  }),
  ...on(over(SHEET, 'bg-wash-strong'), 'text', {
    'text-foreground': 'TopSheet, MobileLanguageSwitcher',
  }),
  ...on(DIALOG, 'text', {
    'text-muted': 'CompetitionResults, DefenseConversation, DefenseTurn',
    'text-muted-foreground': 'DefenseFeedbackPrompt, AuthorVerdict',
    'text-foreground': 'CompetitionResults, ConversationDialog',
    'text-warning-light': 'EditedSinceNote, CompetitionClock',
    'text-error-light': 'MathildaLibraryModal, DefensePhotoCapNote',
    'text-success-light': 'GradeFinalPress',
    'text-brand-light': 'TurnCard, DefenseTurn',
    'text-link': 'HostedCompetitionEntryDialog',
    'text-problem-light': 'DefenseTargetLabel, ConversationDialog',
    'text-theorem-light': 'ConversationDialog',
    'text-exercise-light': 'ConversationDialog',
    'text-example-light': 'ConversationDialog',
    'text-definition-light': 'ConversationDialog',
    'text-attempt-fallback': 'TurnAttemptsModal',
    'text-attempt-flagged': 'TurnAttemptsModal',
    'text-focus-light': 'CommentItem',
  }),
  ...on(DIALOG, 'large', {
    'text-foreground': 'Modal',
  }),
  ...on(DIALOG, 'icon', {
    'text-faint': 'ProblemBand, RulesList',
    'text-success-light': 'EditableTextField',
    'text-error-light': 'EditableTextField',
    'text-focus-light': 'CountBadge, CommentModal',
  }),
  ...on(DIALOG, 'edge', {
    'border-faint': 'RichMathEditorFrame, FeedbackDialog',
    'border-focus-light': 'field-focus',
  }),
  ...on(over(DIALOG, 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'CompetitionResults, GradePanel',
  }),
  ...on(over(DIALOG, 'bg-brand/fill-strong'), 'text', {
    'text-brand-foreground': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-brand/tint'), 'text', {
    'text-muted': 'CompetitionResults, TurnCard',
    'text-foreground': 'CompetitionResults',
    'text-link': 'CompetitionResults',
    'text-brand-light': 'GuideSearch',
  }),
  ...on(over(DIALOG, 'bg-card'), 'text', {
    'text-muted': 'DefenseConversation, GradeFinalPress',
  }),
  ...on(over(DIALOG, 'bg-error/fill'), 'text', {
    'text-error-foreground': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-error/fill-strong'), 'text', {
    'text-error-foreground': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-error/tint'), 'text', {
    'text-error-light': 'FinishEntryDialog, HostedCompetitionEntryDialog',
  }),
  ...on(over(DIALOG, 'bg-error/tint'), 'icon', {
    'text-error-light': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-focus-solid'), 'text', {
    'text-focus-foreground': 'CommentModal',
  }),
  ...on(over(DIALOG, 'bg-focus/tint'), 'text', {
    'text-foreground': 'GradeClaimControl',
    'text-muted-foreground': 'GradeClaimControl',
  }),
  ...on(over(DIALOG, 'bg-focus/tint'), 'icon', {
    'text-focus-light': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-hover'), 'text', {
    'text-foreground': 'ConversationDialogBody, HintLadder',
    'text-muted': 'ConversationDialogBody, GradePanel',
    'text-muted-foreground': 'ConfirmDialog, RichMathEditorSpoiler',
    'text-link': 'RichMathEditorRenderer',
  }),
  ...on(over(DIALOG, 'bg-hover'), 'icon', {
    'text-muted-foreground': 'CompetitionBrowserModal, ManageListsModal',
  }),
  ...on(over(DIALOG, 'bg-panel'), 'text', {
    'text-foreground': 'MathildaLibraryModal',
    'text-muted': 'MathildaLibraryModal',
    'text-link': 'MathildaLibraryModal',
  }),
  ...on(over(DIALOG, 'bg-panel'), 'icon', {
    'text-brand-light': 'MathildaLibraryModal',
  }),
  ...on(over(DIALOG, 'bg-raised'), 'text', {
    'text-muted-foreground': 'DefenseConversation, GradeFinalPress',
    'text-foreground': 'DefenseTranscript',
    'text-muted': 'UsernameForm',
  }),
  ...on(over(DIALOG, 'bg-raised'), 'icon', {
    'text-muted-foreground': 'ContactForm',
    'text-muted': 'CompetitionBrowserModal',
  }),
  ...on(over(DIALOG, 'bg-scrim'), 'text', {
    'text-muted-foreground': 'PromptTextModal',
  }),
  ...on(over(DIALOG, 'bg-surface'), 'text', {
    'text-muted-foreground': 'DefenseTranscript',
    'text-muted': 'ContactForm',
    'text-brand-light': 'LoginButton',
    'text-brand-mid': 'LoginButton',
  }),
  ...on(over(DIALOG, 'bg-surface'), 'icon', {
    'text-foreground': 'ContactForm',
    'text-muted': 'ImageWithLoader',
  }),
  ...on(over(DIALOG, 'bg-warning/fill'), 'text', {
    'text-warning-foreground': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-warning/fill-strong'), 'text', {
    'text-warning-foreground': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-warning/tint'), 'icon', {
    'text-warning-light': 'ConfirmDialog',
  }),
  ...on(over(DIALOG, 'bg-wash'), 'text', {
    'text-warning-light': 'ConversationDialogBody',
    'text-muted': 'DefenseTargetLabel, MathildaDefenseRow',
    'text-problem-light': 'DefenseTargetLabel, MathildaDefenseRow',
    'text-theorem-light': 'MathildaDefenseRow',
    'text-exercise-light': 'MathildaDefenseRow',
    'text-example-light': 'MathildaDefenseRow',
    'text-definition-light': 'MathildaDefenseRow',
    'text-muted-foreground': 'GradePanel',
    'text-foreground': 'RichMathEditorInputArea, DefenseComposer',
    'text-error-light': 'RichMathEditorFooter, DefenseComposer',
    'text-success-light': 'ReviewNoteHeader',
    'text-link-hover': 'ManageListsModal',
    'text-brand-light': 'RichMathEditorRenderer',
  }),
  ...on(over(DIALOG, 'bg-wash'), 'icon', {
    'text-muted': 'DefensePhotoSideBySide',
  }),
  ...on(over(DIALOG, 'bg-wash'), 'edge', {
    'border-muted': 'FeedbackDialog',
  }),
  ...on(over(DIALOG, 'bg-hover', 'bg-wash'), 'edge', {
    'border-muted': 'FeedbackDialog',
  }),
  ...on(over(DIALOG, 'bg-wash-strong'), 'text', {
    'text-foreground': 'HintLadder, GradePanel',
    'text-muted-foreground': 'GradeClaimControl, FeedbackDialog, MathildaDefenseRow',
    'text-problem-light': 'MathildaDefenseRow',
    'text-theorem-light': 'MathildaDefenseRow',
    'text-exercise-light': 'MathildaDefenseRow',
    'text-example-light': 'MathildaDefenseRow',
    'text-definition-light': 'MathildaDefenseRow',
    'text-brand-light': 'guide-rich-description',
  }),
  ...on(over(DIALOG, 'bg-brand/tint', 'bg-hover'), 'text', {
    'text-foreground': 'DefenseTurn',
    'text-brand-light': 'GuideSearch',
  }),
  ...on(over(DIALOG, 'bg-card', 'bg-brand/fill-strong'), 'text', {
    'text-brand-foreground': 'DefenseHistoryMenu',
  }),
  ...on(over(DIALOG, 'bg-focus/tint', 'bg-focus/tint-strong'), 'text', {
    'text-foreground': 'GradeClaimControl',
  }),
  ...on(over(DIALOG, 'bg-hover', 'bg-error/tint'), 'text', {
    'text-error-light': 'MathildaDefenseRow',
  }),
  ...on(over(DIALOG, 'bg-hover', 'bg-hover'), 'text', {
    'text-foreground': 'ReviewNoteCard',
    'text-muted-foreground': 'CompetitionBrowserModal',
  }),
  ...on(over(DIALOG, 'bg-surface', 'bg-wash'), 'text', {
    'text-foreground': 'RichMathEditorInputArea',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-brand/fill'), 'text', {
    'text-brand-foreground': 'RichMathEditorFooter',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-brand/tint'), 'text', {
    'text-brand-light': 'RichMathEditorToolbarButton',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-brand/tint-strong'), 'text', {
    'text-brand-light': 'RichMathEditorToolbarButton',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-success/tint'), 'text', {
    'text-success-light': 'ReviewNoteHeader',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-wash'), 'text', {
    'text-foreground': 'ReviewNoteCard',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-hover'), 'text', {
    'text-foreground': 'RichMathEditorToolbarButton',
  }),
  ...on(over(DIALOG, 'bg-wash-strong', 'bg-hover'), 'text', {
    'text-foreground': 'MathildaDefenseRow',
  }),
  ...on(over(DIALOG, 'bg-wash', 'bg-wash-strong'), 'text', {
    'text-muted-foreground': 'ReviewNoteHeader',
  }),
]
