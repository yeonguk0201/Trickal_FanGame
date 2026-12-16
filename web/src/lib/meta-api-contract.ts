export type SkillType = "LOW_GRADE" | "HIGH_GRADE";

export interface ApiSuccess<T> {
  success: true;
  data: T;
}

export interface ApiFailure {
  success: false;
  error: { code: string; message: string };
}

export interface CharacterSummaryDto {
  id: string;
  name: string;
}

export interface CharacterProgressDto {
  characterId: string;
  characterName?: string;
  level: number;
  maxLevel?: number;
  experience: number;
  experienceToNextLevel: number;
  skillPoints: number;
  lowGradeSkillLevel: number;
  highGradeSkillLevel: number;
  maxSkillLevel?: number;
}

export interface CreateRunResultDto {
  runId: string;
  experienceGained: number;
  progress: CharacterProgressDto;
}

export interface UserProfileDto {
  id: string;
  nickname: string;
  stats: {
    totalRuns: number;
    clears: number;
    winRate: number;
    averagePlayTime: number;
    averageFloor: number;
    highestFloor: number;
  };
  characterProgress: CharacterProgressDto[];
}

export interface UserSearchResultDto {
  nickname: string;
}

// Diff-3: the difficulty a Run was played on (backend src/contracts/run-difficulty.ts). Runs saved before it are
// difficulty-normal. On screen: 버터·기본·칸나.
export const RUN_DIFFICULTIES = [
  { id: "difficulty-butter", label: "버터" },
  { id: "difficulty-normal", label: "기본" },
  { id: "difficulty-kanna", label: "칸나" },
] as const;

export type RunDifficultyId = (typeof RUN_DIFFICULTIES)[number]["id"];

export const DEFAULT_RUN_DIFFICULTY: RunDifficultyId = "difficulty-normal";

export function difficultyLabel(id: string | null | undefined): string {
  return RUN_DIFFICULTIES.find((difficulty) => difficulty.id === id)?.label ?? "기본";
}

export interface RunSummaryDto {
  runId: string;
  character: CharacterSummaryDto;
  reachedFloor: number;
  playTime: number;
  isCleared: boolean;
  killCount: number;
  endedAt: string;
  difficulty: RunDifficultyId;
}

export interface RunHistoryDto {
  runs: RunSummaryDto[];
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

export interface RunItemDto {
  itemId: string;
  name: string;
  rarity: string;
  floor: number;
  order: number;
  acquiredAt: string;
}

export interface RunDetailDto {
  id: string;
  user: { id: string; nickname: string };
  character: CharacterSummaryDto;
  gameVersion: string;
  startedAt: string;
  endedAt: string;
  playTime: number;
  reachedFloor: number;
  isCleared: boolean;
  killCount: number;
  deathReason: string | null;
  // Luck-3: the player's luck when the Run ended. 0 for Runs saved before it.
  luck: number;
  difficulty: RunDifficultyId;
  items: RunItemDto[];
}

export interface StatisticsOverviewDto {
  totalUsers: number;
  totalRuns: number;
  totalClears: number;
  clearRate: number;
  averagePlayTime: number;
  averageReachedFloor: number;
  highestReachedFloor: number;
}

export interface CharacterStatisticsDto {
  characterId: string;
  characterName: string;
  totalRuns: number;
  clears: number;
  clearRate: number;
  averageReachedFloor: number;
  averagePlayTime: number;
}

export interface ItemStatisticsDto {
  itemId: string;
  itemName: string;
  acquiredRunCount: number;
  selectionRate: number;
  clearCountAfterAcquisition: number;
  clearRateAfterAcquisition: number;
}

export interface FloorStatisticsDto {
  floor: number;
  reachedRunCount: number;
  reachRate: number;
  deathCount: number;
  deathRate: number;
  clearCount: number;
  clearRate: number;
}

export type RankingType = "highest-floor" | "fastest-clear" | "most-clears";

export interface RunRankingDto {
  rank: number;
  nickname: string;
  runId: string;
  character: CharacterSummaryDto;
  reachedFloor: number;
  playTime: number;
  endedAt: string;
}

export interface ClearRankingDto {
  rank: number;
  nickname: string;
  clears: number;
  totalRuns: number;
}

export interface RankingMetaDto {
  type: RankingType;
  difficulty: RunDifficultyId;
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

// Feedback board (backend src/modules/feedback). Private posts list with title null; their body comes only from unlock.
export type FeedbackKind = "BUG" | "BALANCE" | "OPINION";

export interface FeedbackSummaryDto {
  id: string;
  kind: FeedbackKind;
  title: string | null;
  isPrivate: boolean;
  nickname: string | null;
  gameVersion: string | null;
  createdAt: string;
}

export interface FeedbackPostDto {
  id: string;
  kind: FeedbackKind;
  title: string;
  body: string;
  isPrivate: boolean;
  nickname: string | null;
  gameVersion: string | null;
  createdAt: string;
}

export interface FeedbackListDto {
  posts: FeedbackSummaryDto[];
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

// Admin screen (backend admin/feedback, Authorization: Bearer token). Every post, private and hidden ones included.
export interface AdminFeedbackPostDto extends FeedbackPostDto {
  isHidden: boolean;
}

export interface AdminFeedbackListDto {
  posts: AdminFeedbackPostDto[];
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

export interface CreateFeedbackRequest {
  kind: FeedbackKind;
  title: string;
  body: string;
  isPrivate: boolean;
  password: string;
  nickname?: string;
  gameVersion?: string;
}

// Site notices (backend src/modules/notices). The list carries title and date; the body comes with the detail.
export interface NoticeSummaryDto {
  id: string;
  title: string;
  createdAt: string;
}

export interface NoticeDto extends NoticeSummaryDto {
  body: string;
  updatedAt: string;
}

export interface NoticeListDto {
  notices: NoticeSummaryDto[];
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

// Admin screen (backend admin/notices, same Bearer token as admin/feedback). Hidden notices (drafts) included.
export interface AdminNoticeDto extends NoticeDto {
  isHidden: boolean;
}

export interface AdminNoticeListDto {
  notices: AdminNoticeDto[];
  page: number;
  limit: number;
  total: number;
  totalPages: number;
}

export interface NoticeWriteRequest {
  title: string;
  body: string;
  isHidden: boolean;
}
