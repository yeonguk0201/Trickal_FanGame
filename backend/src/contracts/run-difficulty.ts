// Diff-3 (docs/plans/active/42-beta-feedback-patch-plan.md §2.4): the difficulty a Run was played on. The IDs
// are stable keys shared with Unity `DifficultyDefinition.id` (game/Assets/Resources/Difficulty). Records saved
// before Diff-3, and pending requests without the field, count as normal.
export const RUN_DIFFICULTY_IDS = [
  'difficulty-butter',
  'difficulty-normal',
  'difficulty-kanna',
] as const;

export type RunDifficultyId = (typeof RUN_DIFFICULTY_IDS)[number];

export const DEFAULT_RUN_DIFFICULTY: RunDifficultyId = 'difficulty-normal';

export function isRunDifficultyId(value: unknown): value is RunDifficultyId {
  return (
    typeof value === 'string' &&
    (RUN_DIFFICULTY_IDS as readonly string[]).includes(value)
  );
}

export function normalizeRunDifficulty(
  value: string | null | undefined,
): RunDifficultyId {
  return isRunDifficultyId(value) ? value : DEFAULT_RUN_DIFFICULTY;
}
