import { Injectable } from '@nestjs/common';
import { PrismaService } from '../../database/prisma.service';

export type NoticeRecord = {
  id: string;
  title: string;
  body: string;
  isHidden: boolean;
  createdAt: Date;
  updatedAt: Date;
};

type NoticeInput = Pick<NoticeRecord, 'title' | 'body' | 'isHidden'>;

const NEWEST_FIRST = [{ createdAt: 'desc' as const }, { id: 'desc' as const }];

@Injectable()
export class NoticesRepository {
  constructor(private readonly prisma: PrismaService) {}

  // Public list: hidden notices left out. Admin list (includeHidden): every notice.
  async list(includeHidden: boolean, page: number, limit: number) {
    const where = includeHidden ? {} : { isHidden: false };
    const [notices, total] = await this.prisma.$transaction([
      this.prisma.notice.findMany({
        where,
        orderBy: NEWEST_FIRST,
        skip: (page - 1) * limit,
        take: limit,
      }),
      this.prisma.notice.count({ where }),
    ]);
    return { notices, total };
  }

  findVisible(id: string): Promise<NoticeRecord | null> {
    return this.prisma.notice.findFirst({ where: { id, isHidden: false } });
  }

  create(input: NoticeInput): Promise<NoticeRecord> {
    return this.prisma.notice.create({ data: input });
  }

  // Null when there is no such notice.
  async update(
    id: string,
    input: Partial<NoticeInput>,
  ): Promise<NoticeRecord | null> {
    const { count } = await this.prisma.notice.updateMany({
      where: { id },
      data: input,
    });
    return count > 0 ? this.prisma.notice.findUnique({ where: { id } }) : null;
  }

  // True when a notice was removed.
  async delete(id: string): Promise<boolean> {
    const { count } = await this.prisma.notice.deleteMany({ where: { id } });
    return count > 0;
  }
}
