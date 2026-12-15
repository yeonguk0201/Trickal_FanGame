import { Type } from 'class-transformer';
import { IsEnum, IsIn, IsInt, IsOptional, Max, Min } from 'class-validator';
import {
  RUN_DIFFICULTY_IDS,
  type RunDifficultyId,
} from '../../../contracts/run-difficulty';

export enum RankingType {
  HIGHEST_FLOOR = 'highest-floor',
  FASTEST_CLEAR = 'fastest-clear',
  MOST_CLEARS = 'most-clears',
}

export class GetRankingsQueryDto {
  @IsOptional()
  @IsEnum(RankingType)
  type?: RankingType;

  // Diff-3 (D9): rankings are split by difficulty; missing means normal.
  @IsOptional()
  @IsIn(RUN_DIFFICULTY_IDS)
  difficulty?: RunDifficultyId;

  @IsOptional()
  @Type(() => Number)
  @IsInt()
  @Min(1)
  @Max(1000000)
  page?: number;

  @IsOptional()
  @Type(() => Number)
  @IsInt()
  @Min(1)
  @Max(100)
  limit?: number;
}
