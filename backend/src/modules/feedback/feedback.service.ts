import { HttpStatus, Injectable } from '@nestjs/common';
import { ApiException } from '../../common/exceptions/api.exception';
import { CreateFeedbackDto } from './dto/create-feedback.dto';
import { ListFeedbackQueryDto } from './dto/list-feedback-query.dto';
import {
  hashFeedbackPassword,
  verifyFeedbackPassword,
} from './feedback-password';
import { FeedbackAction, FeedbackRateLimiter } from './feedback-rate-limiter';
import { FeedbackRecord, FeedbackRepository } from './feedback.repository';

const UUID_PATTERN =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const DEFAULT_LIMIT = 20;

@Injectable()
export class FeedbackService {
  constructor(
    private readonly repository: FeedbackRepository,
    private readonly rateLimiter: FeedbackRateLimiter,
  ) {}

  async list(query: ListFeedbackQueryDto) {
    const page = query.page ?? 1;
    const limit = query.limit ?? DEFAULT_LIMIT;
    const { posts, total } = await this.repository.list(
      query.kind,
      page,
      limit,
    );
    return {
      data: posts.map(toSummary),
      meta: { page, limit, total, totalPages: Math.ceil(total / limit) },
    };
  }

  async create(dto: CreateFeedbackDto, clientKey: string) {
    this.consume('write', clientKey);
    const post = await this.repository.create({
      kind: dto.kind,
      title: dto.title,
      body: dto.body,
      isPrivate: dto.isPrivate,
      passwordHash: await hashFeedbackPassword(dto.password),
      nickname: dto.nickname ?? null,
      gameVersion: dto.gameVersion ?? null,
    });
    return toDetail(post);
  }

  // Public posts only; a private post answers FEEDBACK_PRIVATE so the site can ask for the password.
  async get(id: string) {
    const post = await this.find(id);
    if (post.isPrivate) {
      throw new ApiException(
        HttpStatus.FORBIDDEN,
        'FEEDBACK_PRIVATE',
        '비공개 글입니다. 비밀번호를 입력해 주세요.',
      );
    }
    return toDetail(post);
  }

  async unlock(id: string, password: string, clientKey: string) {
    this.consume('password', clientKey);
    const post = await this.find(id);
    await this.checkPassword(post, password);
    return toDetail(post);
  }

  async delete(id: string, password: string, clientKey: string) {
    this.consume('password', clientKey);
    const post = await this.find(id);
    await this.checkPassword(post, password);
    await this.repository.delete(post.id);
    return { id: post.id };
  }

  private async find(id: string) {
    const post = UUID_PATTERN.test(id)
      ? await this.repository.findVisible(id)
      : null;
    if (!post) {
      throw new ApiException(
        HttpStatus.NOT_FOUND,
        'FEEDBACK_NOT_FOUND',
        '글을 찾을 수 없습니다.',
      );
    }
    return post;
  }

  private async checkPassword(post: FeedbackRecord, password: string) {
    if (!(await verifyFeedbackPassword(password, post.passwordHash))) {
      throw new ApiException(
        HttpStatus.FORBIDDEN,
        'FEEDBACK_PASSWORD_MISMATCH',
        '비밀번호가 맞지 않습니다.',
      );
    }
  }

  private consume(action: FeedbackAction, clientKey: string) {
    if (!this.rateLimiter.tryConsume(action, clientKey)) {
      throw new ApiException(
        HttpStatus.TOO_MANY_REQUESTS,
        'RATE_LIMITED',
        '요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.',
      );
    }
  }
}

function toSummary(post: FeedbackRecord) {
  return {
    id: post.id,
    kind: post.kind,
    // Private posts show only that they exist.
    title: post.isPrivate ? null : post.title,
    isPrivate: post.isPrivate,
    nickname: post.nickname,
    gameVersion: post.gameVersion,
    createdAt: post.createdAt.toISOString(),
  };
}

function toDetail(post: FeedbackRecord) {
  return {
    id: post.id,
    kind: post.kind,
    title: post.title,
    body: post.body,
    isPrivate: post.isPrivate,
    nickname: post.nickname,
    gameVersion: post.gameVersion,
    createdAt: post.createdAt.toISOString(),
  };
}
