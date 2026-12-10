export const FEEDBACK_KINDS = ['BUG', 'BALANCE', 'OPINION'] as const;
export type FeedbackKind = (typeof FEEDBACK_KINDS)[number];

export const FEEDBACK_LIMITS = {
  titleMin: 2,
  titleMax: 60,
  bodyMin: 5,
  bodyMax: 3000,
  passwordMin: 4,
  passwordMax: 64,
  nicknameMax: 20,
  gameVersionMax: 32,
} as const;
