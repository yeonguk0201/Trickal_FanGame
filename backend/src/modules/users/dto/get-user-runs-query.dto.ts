import { Type } from 'class-transformer';
import { IsIn, IsInt, IsOptional, Max, Min } from 'class-validator';
import {
  RUN_DIFFICULTY_IDS,
  type RunDifficultyId,
} from '../../../contracts/run-difficulty';

export class GetUserRunsQueryDto {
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

  // Diff-3: optional filter; missing lists every difficulty.
  @IsOptional()
  @IsIn(RUN_DIFFICULTY_IDS)
  difficulty?: RunDifficultyId;
}
