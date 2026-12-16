import { Transform } from 'class-transformer';
import {
  IsBoolean,
  IsOptional,
  IsString,
  MaxLength,
  MinLength,
} from 'class-validator';
import { NOTICE_LIMITS } from '../notices.types';

const trim = ({ value }: { value: unknown }) =>
  typeof value === 'string' ? value.trim() : value;

export class CreateNoticeDto {
  @Transform(trim)
  @IsString()
  @MinLength(NOTICE_LIMITS.titleMin)
  @MaxLength(NOTICE_LIMITS.titleMax)
  title: string;

  @Transform(trim)
  @IsString()
  @MinLength(NOTICE_LIMITS.bodyMin)
  @MaxLength(NOTICE_LIMITS.bodyMax)
  body: string;

  // true saves a draft that only the admin screen shows.
  @IsOptional()
  @IsBoolean()
  isHidden?: boolean;
}

// Every field is optional; a request with none changes nothing but still answers the notice.
export class UpdateNoticeDto {
  @IsOptional()
  @Transform(trim)
  @IsString()
  @MinLength(NOTICE_LIMITS.titleMin)
  @MaxLength(NOTICE_LIMITS.titleMax)
  title?: string;

  @IsOptional()
  @Transform(trim)
  @IsString()
  @MinLength(NOTICE_LIMITS.bodyMin)
  @MaxLength(NOTICE_LIMITS.bodyMax)
  body?: string;

  @IsOptional()
  @IsBoolean()
  isHidden?: boolean;
}
