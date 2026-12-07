import {
  Body,
  Controller,
  Delete,
  Get,
  HttpCode,
  HttpStatus,
  Param,
  Post,
  Query,
  Req,
} from '@nestjs/common';
import type { Request } from 'express';
import { CreateFeedbackDto } from './dto/create-feedback.dto';
import { FeedbackPasswordDto } from './dto/feedback-password.dto';
import { ListFeedbackQueryDto } from './dto/list-feedback-query.dto';
import { FeedbackService } from './feedback.service';

@Controller('feedback')
export class FeedbackController {
  constructor(private readonly feedbackService: FeedbackService) {}

  @Get()
  async list(@Query() query: ListFeedbackQueryDto) {
    const { data, meta } = await this.feedbackService.list(query);
    return { success: true, data, meta };
  }

  @Post()
  @HttpCode(HttpStatus.CREATED)
  async create(@Body() dto: CreateFeedbackDto, @Req() req: Request) {
    const data = await this.feedbackService.create(dto, clientKey(req));
    return { success: true, data };
  }

  @Get(':id')
  async get(@Param('id') id: string) {
    const data = await this.feedbackService.get(id);
    return { success: true, data };
  }

  @Post(':id/unlock')
  @HttpCode(HttpStatus.OK)
  async unlock(
    @Param('id') id: string,
    @Body() dto: FeedbackPasswordDto,
    @Req() req: Request,
  ) {
    const data = await this.feedbackService.unlock(
      id,
      dto.password,
      clientKey(req),
    );
    return { success: true, data };
  }

  @Delete(':id')
  async delete(
    @Param('id') id: string,
    @Body() dto: FeedbackPasswordDto,
    @Req() req: Request,
  ) {
    const data = await this.feedbackService.delete(
      id,
      dto.password,
      clientKey(req),
    );
    return { success: true, data };
  }
}

// main.ts trusts one proxy hop, so req.ip is the client address Render's proxy saw.
function clientKey(req: Request): string {
  return req.ip ?? 'unknown';
}
