import { Injectable } from '@nestjs/common';
import { PrismaService } from '../../database/prisma.service';
import type { FeedbackKind } from './feedback.types';

export type FeedbackRecord = {
  id: string;
  kind: string;
  title: string;
  body: string;
  isPrivate: boolean;
  passwordHash: string;
  nickname: string | null;
  gameVersion: string | null;
  createdAt: Date;
};

export type FeedbackAdminRecord = FeedbackRecord & { isHidden: boolean };

type CreateFeedbackInput = Omit<FeedbackRecord, 'id' | 'createdAt'>;

@Injectable()
export class FeedbackRepository {
  constructor(private readonly prisma: PrismaService) {}

  create(input: CreateFeedbackInput): Promise<FeedbackRecord> {
    return this.prisma.feedbackPost.create({ data: input });
  }

  async list(kind: FeedbackKind | undefined, page: number, limit: number) {
    const where = { isHidden: false, ...(kind ? { kind } : {}) };
    const [posts, total] = await this.prisma.$transaction([
      this.prisma.feedbackPost.findMany({
        where,
        orderBy: [{ createdAt: 'desc' }, { id: 'desc' }],
        skip: (page - 1) * limit,
        take: limit,
      }),
      this.prisma.feedbackPost.count({ where }),
    ]);
    return { posts, total };
  }

  findVisible(id: string): Promise<FeedbackRecord | null> {
    return this.prisma.feedbackPost.findFirst({
      where: { id, isHidden: false },
    });
  }

  // Admin list: hidden posts included.
  async listAll(kind: FeedbackKind | undefined, page: number, limit: number) {
    const where = kind ? { kind } : {};
    const [posts, total] = await this.prisma.$transaction([
      this.prisma.feedbackPost.findMany({
        where,
        orderBy: [{ createdAt: 'desc' }, { id: 'desc' }],
        skip: (page - 1) * limit,
        take: limit,
      }),
      this.prisma.feedbackPost.count({ where }),
    ]);
    return { posts: posts as FeedbackAdminRecord[], total };
  }

  async setHidden(id: string, isHidden: boolean): Promise<boolean> {
    const { count } = await this.prisma.feedbackPost.updateMany({
      where: { id },
      data: { isHidden },
    });
    return count > 0;
  }

  // True when a post was removed.
  async delete(id: string): Promise<boolean> {
    const { count } = await this.prisma.feedbackPost.deleteMany({
      where: { id },
    });
    return count > 0;
  }
}
