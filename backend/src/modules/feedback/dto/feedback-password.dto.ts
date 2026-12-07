import { IsString, MaxLength, MinLength } from 'class-validator';
import { FEEDBACK_LIMITS } from '../feedback.types';

export class FeedbackPasswordDto {
  @IsString()
  @MinLength(1)
  @MaxLength(FEEDBACK_LIMITS.passwordMax)
  password: string;
}
