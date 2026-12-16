import { Module } from '@nestjs/common';
import { FeedbackAdminController } from './admin/feedback-admin.controller';
import {
  FEEDBACK_ADMIN_TOKEN,
  FeedbackAdminGuard,
  readFeedbackAdminToken,
} from './admin/feedback-admin.guard';
import { FeedbackAdminService } from './admin/feedback-admin.service';
import { FeedbackController } from './feedback.controller';
import { FeedbackRateLimiter } from './feedback-rate-limiter';
import { FeedbackRepository } from './feedback.repository';
import { FeedbackService } from './feedback.service';

@Module({
  controllers: [FeedbackController, FeedbackAdminController],
  providers: [
    FeedbackService,
    FeedbackRepository,
    FeedbackRateLimiter,
    FeedbackAdminService,
    FeedbackAdminGuard,
    {
      provide: FEEDBACK_ADMIN_TOKEN,
      useFactory: () => readFeedbackAdminToken(process.env),
    },
  ],
  // The notices admin routes share this guard, token and lockout.
  exports: [FeedbackAdminGuard, FeedbackRateLimiter, FEEDBACK_ADMIN_TOKEN],
})
export class FeedbackModule {}
