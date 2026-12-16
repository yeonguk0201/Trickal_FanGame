import {
  Body,
  Controller,
  Delete,
  Get,
  Header,
  HttpCode,
  HttpStatus,
  Param,
  Patch,
  Post,
  Query,
  UseGuards,
} from '@nestjs/common';
import { FeedbackAdminGuard } from '../../feedback/admin/feedback-admin.guard';
import { ListNoticesQueryDto } from '../dto/list-notices-query.dto';
import { NoticesService } from '../notices.service';
import { CreateNoticeDto, UpdateNoticeDto } from './notice-admin.dto';

// Same developer token as the feedback admin (`Authorization: Bearer <FEEDBACK_ADMIN_TOKEN>`). Drafts come back here,
// so no caching.
@Controller('admin/notices')
@UseGuards(FeedbackAdminGuard)
export class NoticesAdminController {
  constructor(private readonly noticesService: NoticesService) {}

  @Get()
  @Header('Cache-Control', 'no-store')
  async list(@Query() query: ListNoticesQueryDto) {
    const { data, meta } = await this.noticesService.listAll(query);
    return { success: true, data, meta };
  }

  @Post()
  @HttpCode(HttpStatus.CREATED)
  @Header('Cache-Control', 'no-store')
  async create(@Body() dto: CreateNoticeDto) {
    const data = await this.noticesService.create(dto);
    return { success: true, data };
  }

  @Patch(':id')
  @Header('Cache-Control', 'no-store')
  async update(@Param('id') id: string, @Body() dto: UpdateNoticeDto) {
    const data = await this.noticesService.update(id, dto);
    return { success: true, data };
  }

  @Delete(':id')
  @Header('Cache-Control', 'no-store')
  async delete(@Param('id') id: string) {
    const data = await this.noticesService.delete(id);
    return { success: true, data };
  }
}
