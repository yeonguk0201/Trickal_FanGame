import { IsBoolean } from 'class-validator';

export class UpdateFeedbackAdminDto {
  @IsBoolean()
  isHidden!: boolean;
}
