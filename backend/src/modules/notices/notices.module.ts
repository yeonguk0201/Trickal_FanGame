import { Module } from '@nestjs/common';
import { FeedbackModule } from '../feedback/feedback.module';
import { NoticesAdminController } from './admin/notices-admin.controller';
import { NoticesController } from './notices.controller';
import { NoticesRepository } from './notices.repository';
import { NoticesService } from './notices.service';

// The admin routes reuse the feedback module's guard, token and failure lockout.
@Module({
  imports: [FeedbackModule],
  controllers: [NoticesController, NoticesAdminController],
  providers: [NoticesService, NoticesRepository],
})
export class NoticesModule {}
