import {
  Body,
  Controller,
  Delete,
  Get,
  Header,
  Param,
  Patch,
  Query,
  UseGuards,
} from '@nestjs/common';
import { ListFeedbackQueryDto } from '../dto/list-feedback-query.dto';
import { FeedbackAdminGuard } from './feedback-admin.guard';
import { FeedbackAdminService } from './feedback-admin.service';
import { UpdateFeedbackAdminDto } from './update-feedback-admin.dto';

// Every route needs `Authorization: Bearer <FEEDBACK_ADMIN_TOKEN>`. Responses carry private bodies, so no caching.
@Controller('admin/feedback')
@UseGuards(FeedbackAdminGuard)
export class FeedbackAdminController {
  constructor(private readonly adminService: FeedbackAdminService) {}

  @Get()
  @Header('Cache-Control', 'no-store')
  async list(@Query() query: ListFeedbackQueryDto) {
    const { data, meta } = await this.adminService.list(query);
    return { success: true, data, meta };
  }

  @Patch(':id')
  @Header('Cache-Control', 'no-store')
  async update(@Param('id') id: string, @Body() dto: UpdateFeedbackAdminDto) {
    const data = await this.adminService.setHidden(id, dto.isHidden);
    return { success: true, data };
  }

  @Delete(':id')
  @Header('Cache-Control', 'no-store')
  async delete(@Param('id') id: string) {
    const data = await this.adminService.delete(id);
    return { success: true, data };
  }
}
