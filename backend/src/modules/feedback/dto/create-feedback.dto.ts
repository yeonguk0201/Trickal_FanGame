import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsIn,
  IsOptional,
  IsString,
  MaxLength,
  MinLength,
} from 'class-validator';
import {
  FEEDBACK_KINDS,
  FEEDBACK_LIMITS,
  type FeedbackKind,
} from '../feedback.types';

const trim = ({ value }: { value: unknown }) =>
  typeof value === 'string' ? value.trim() : value;
// Optional text: blank becomes absent so the DB stores null.
const trimOptional = ({ value }: { value: unknown }) => {
  if (typeof value !== 'string') return value;
  const trimmed = value.trim();
  return trimmed.length > 0 ? trimmed : undefined;
};

export class CreateFeedbackDto {
  @IsIn(FEEDBACK_KINDS)
  kind: FeedbackKind;

  @Transform(trim)
  @IsString()
  @MinLength(FEEDBACK_LIMITS.titleMin)
  @MaxLength(FEEDBACK_LIMITS.titleMax)
  title: string;

  @Transform(trim)
  @IsString()
  @MinLength(FEEDBACK_LIMITS.bodyMin)
  @MaxLength(FEEDBACK_LIMITS.bodyMax)
  body: string;

  @IsBoolean()
  isPrivate: boolean;

  @IsString()
  @MinLength(FEEDBACK_LIMITS.passwordMin)
  @MaxLength(FEEDBACK_LIMITS.passwordMax)
  password: string;

  @IsOptional()
  @Transform(trimOptional)
  @IsString()
  @MaxLength(FEEDBACK_LIMITS.nicknameMax)
  nickname?: string;

  @IsOptional()
  @Transform(trimOptional)
  @IsString()
  @MaxLength(FEEDBACK_LIMITS.gameVersionMax)
  gameVersion?: string;
}
