import { Controller, Get, Param, Query } from '@nestjs/common';
import { ListNoticesQueryDto } from './dto/list-notices-query.dto';
import { NoticesService } from './notices.service';

@Controller('notices')
export class NoticesController {
  constructor(private readonly noticesService: NoticesService) {}

  @Get()
  async list(@Query() query: ListNoticesQueryDto) {
    const { data, meta } = await this.noticesService.list(query);
    return { success: true, data, meta };
  }

  @Get(':id')
  async get(@Param('id') id: string) {
    const data = await this.noticesService.get(id);
    return { success: true, data };
  }
}
