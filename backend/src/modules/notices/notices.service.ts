import { HttpStatus, Injectable, Logger } from '@nestjs/common';
import { ApiException } from '../../common/exceptions/api.exception';
import { CreateNoticeDto, UpdateNoticeDto } from './admin/notice-admin.dto';
import { ListNoticesQueryDto } from './dto/list-notices-query.dto';
import { NoticeRecord, NoticesRepository } from './notices.repository';

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const DEFAULT_LIMIT = 20;

@Injectable()
export class NoticesService {
  private readonly logger = new Logger('Notices');

  constructor(private readonly repository: NoticesRepository) {}

  // Public: titles and dates of visible notices. The body comes with the detail.
  async list(query: ListNoticesQueryDto) {
    const { notices, meta } = await this.page(false, query);
    return { data: notices.map(toSummary), meta };
  }

  async get(id: string) {
    const notice = UUID_PATTERN.test(id)
      ? await this.repository.findVisible(id)
      : null;
    if (!notice) throw notFound();
    return toDetail(notice);
  }

  // Admin: hidden notices included, each with its body and hidden flag.
  async listAll(query: ListNoticesQueryDto) {
    const { notices, meta } = await this.page(true, query);
    return { data: notices.map(toAdminDetail), meta };
  }

  async create(dto: CreateNoticeDto) {
    const notice = await this.repository.create({
      title: dto.title,
      body: dto.body,
      isHidden: dto.isHidden ?? false,
    });
    this.logger.log(`created notice ${notice.id}`);
    return toAdminDetail(notice);
  }

  async update(id: string, dto: UpdateNoticeDto) {
    const input = {
      ...(dto.title !== undefined ? { title: dto.title } : {}),
      ...(dto.body !== undefined ? { body: dto.body } : {}),
      ...(dto.isHidden !== undefined ? { isHidden: dto.isHidden } : {}),
    };
    const notice = UUID_PATTERN.test(id)
      ? await this.repository.update(id, input)
      : null;
    if (!notice) throw notFound();
    this.logger.log(`updated notice ${id}`);
    return toAdminDetail(notice);
  }

  async delete(id: string) {
    const deleted = UUID_PATTERN.test(id)
      ? await this.repository.delete(id)
      : false;
    if (!deleted) throw notFound();
    this.logger.log(`deleted notice ${id}`);
    return { id };
  }

  private async page(includeHidden: boolean, query: ListNoticesQueryDto) {
    const page = query.page ?? 1;
    const limit = query.limit ?? DEFAULT_LIMIT;
    const { notices, total } = await this.repository.list(
      includeHidden,
      page,
      limit,
    );
    return {
      notices,
      meta: { page, limit, total, totalPages: Math.ceil(total / limit) },
    };
  }
}

function notFound() {
  return new ApiException(
    HttpStatus.NOT_FOUND,
    'NOTICE_NOT_FOUND',
    '공지를 찾을 수 없습니다.',
  );
}

function toSummary(notice: NoticeRecord) {
  return {
    id: notice.id,
    title: notice.title,
    createdAt: notice.createdAt.toISOString(),
  };
}

function toDetail(notice: NoticeRecord) {
  return {
    ...toSummary(notice),
    body: notice.body,
    updatedAt: notice.updatedAt.toISOString(),
  };
}

function toAdminDetail(notice: NoticeRecord) {
  return { ...toDetail(notice), isHidden: notice.isHidden };
}
