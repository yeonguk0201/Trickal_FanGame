import { HttpStatus, Injectable, Logger } from '@nestjs/common';
import { ApiException } from '../../../common/exceptions/api.exception';
import { ListFeedbackQueryDto } from '../dto/list-feedback-query.dto';
import {
  FeedbackAdminRecord,
  FeedbackRepository,
} from '../feedback.repository';

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const DEFAULT_LIMIT = 20;

// Moderation for the developer: every post with its body, private and hidden ones included. Never the password hash.
@Injectable()
export class FeedbackAdminService {
  private readonly logger = new Logger('FeedbackAdmin');

  constructor(private readonly repository: FeedbackRepository) {}

  async list(query: ListFeedbackQueryDto) {
    const page = query.page ?? 1;
    const limit = query.limit ?? DEFAULT_LIMIT;
    const { posts, total } = await this.repository.listAll(
      query.kind,
      page,
      limit,
    );
    return {
      data: posts.map(toAdminDetail),
      meta: { page, limit, total, totalPages: Math.ceil(total / limit) },
    };
  }

  async setHidden(id: string, isHidden: boolean) {
    const changed = UUID_PATTERN.test(id)
      ? await this.repository.setHidden(id, isHidden)
      : false;
    if (!changed) throw notFound();
    this.logger.log(`${isHidden ? 'hid' : 'unhid'} feedback ${id}`);
    return { id, isHidden };
  }

  async delete(id: string) {
    const deleted = UUID_PATTERN.test(id)
      ? await this.repository.delete(id)
      : false;
    if (!deleted) throw notFound();
    this.logger.log(`deleted feedback ${id}`);
    return { id };
  }
}

function notFound() {
  return new ApiException(
    HttpStatus.NOT_FOUND,
    'FEEDBACK_NOT_FOUND',
    '글을 찾을 수 없습니다.',
  );
}

function toAdminDetail(post: FeedbackAdminRecord) {
  return {
    id: post.id,
    kind: post.kind,
    title: post.title,
    body: post.body,
    isPrivate: post.isPrivate,
    isHidden: post.isHidden,
    nickname: post.nickname,
    gameVersion: post.gameVersion,
    createdAt: post.createdAt.toISOString(),
  };
}
