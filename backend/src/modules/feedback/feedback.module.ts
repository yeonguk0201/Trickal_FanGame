import { Module } from '@nestjs/common';
import { FeedbackController } from './feedback.controller';
import { FeedbackRateLimiter } from './feedback-rate-limiter';
import { FeedbackRepository } from './feedback.repository';
import { FeedbackService } from './feedback.service';

@Module({
  controllers: [FeedbackController],
  providers: [FeedbackService, FeedbackRepository, FeedbackRateLimiter],
})
export class FeedbackModule {}
