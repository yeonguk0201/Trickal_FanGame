import { HttpStatus } from '@nestjs/common';

jest.mock('../../database/prisma.service', () => ({
  PrismaService: class PrismaService {},
}));

import { ApiException } from '../../common/exceptions/api.exception';
import { hashFeedbackPassword } from './feedback-password';
import { FeedbackRateLimiter } from './feedback-rate-limiter';
import { FeedbackRecord, FeedbackRepository } from './feedback.repository';
import { FeedbackService } from './feedback.service';

const ID = '20000000-0000-4000-8000-000000000001';

describe('FeedbackService', () => {
  let repository: {
    create: jest.Mock;
    list: jest.Mock;
    findVisible: jest.Mock;
    delete: jest.Mock;
  };
  let limiter: { tryConsume: jest.Mock };
  let service: FeedbackService;
  let record: FeedbackRecord;

  beforeEach(async () => {
    record = {
      id: ID,
      kind: 'BUG',
      title: '상점 리롤이 두 번 눌려요',
      body: '엔터로 누르면 두 번 바뀌어요.',
      isPrivate: false,
      passwordHash: await hashFeedbackPassword('1234'),
      nickname: '볼따구',
      gameVersion: 'Beta 0.1.0',
      createdAt: new Date('2026-12-11T12:52:00.000Z'),
    };
    repository = {
      create: jest.fn((input: Omit<FeedbackRecord, 'id' | 'createdAt'>) =>
        Promise.resolve({ ...input, id: ID, createdAt: record.createdAt }),
      ),
      list: jest.fn().mockResolvedValue({ posts: [record], total: 41 }),
      findVisible: jest.fn().mockResolvedValue(record),
      delete: jest.fn().mockResolvedValue(undefined),
    };
    limiter = { tryConsume: jest.fn().mockReturnValue(true) };
    service = new FeedbackService(
      repository as unknown as FeedbackRepository,
      limiter as unknown as FeedbackRateLimiter,
    );
  });

  it('hashes the password and never returns it', async () => {
    const data = await service.create(
      {
        kind: 'BUG',
        title: record.title,
        body: record.body,
        isPrivate: true,
        password: 'secret-1',
      },
      'ip',
    );

    const [saved] = repository.create.mock.calls[0] as [FeedbackRecord];
    expect(saved.passwordHash).toMatch(/^scrypt\$/);
    expect(saved.nickname).toBeNull();
    expect(data).not.toHaveProperty('passwordHash');
    expect(data).not.toHaveProperty('password');
    expect(data).toMatchObject({ id: ID, isPrivate: true });
    expect(limiter.tryConsume).toHaveBeenCalledWith('write', 'ip');
  });

  it('hides the title and body of private posts in the list', async () => {
    repository.list.mockResolvedValue({
      posts: [record, { ...record, id: 'x', isPrivate: true }],
      total: 41,
    });

    const result = await service.list({ kind: 'BUG', page: 3 });

    expect(repository.list).toHaveBeenCalledWith('BUG', 3, 20);
    expect(result.meta).toEqual({
      page: 3,
      limit: 20,
      total: 41,
      totalPages: 3,
    });
    expect(result.data[0].title).toBe(record.title);
    expect(result.data[1]).toMatchObject({ title: null, isPrivate: true });
    expect(result.data[1]).not.toHaveProperty('body');
  });

  it('opens a public post but asks for the password on a private one', async () => {
    await expect(service.get(ID)).resolves.toMatchObject({ body: record.body });

    repository.findVisible.mockResolvedValue({ ...record, isPrivate: true });
    await expect(service.get(ID)).rejects.toMatchObject({
      status: HttpStatus.FORBIDDEN,
      response: { error: { code: 'FEEDBACK_PRIVATE' } },
    });
  });

  it('unlocks and deletes only with the right password', async () => {
    repository.findVisible.mockResolvedValue({ ...record, isPrivate: true });

    await expect(service.unlock(ID, '1234', 'ip')).resolves.toMatchObject({
      body: record.body,
    });
    await expect(service.delete(ID, 'wrong', 'ip')).rejects.toMatchObject({
      response: { error: { code: 'FEEDBACK_PASSWORD_MISMATCH' } },
    });
    expect(repository.delete).not.toHaveBeenCalled();

    await expect(service.delete(ID, '1234', 'ip')).resolves.toEqual({ id: ID });
    expect(repository.delete).toHaveBeenCalledWith(ID);
    expect(limiter.tryConsume).toHaveBeenCalledWith('password', 'ip');
  });

  it('answers not found for a malformed or hidden id without a DB call', async () => {
    await expect(service.get('not-a-uuid')).rejects.toMatchObject({
      status: HttpStatus.NOT_FOUND,
    });
    expect(repository.findVisible).not.toHaveBeenCalled();

    repository.findVisible.mockResolvedValue(null);
    await expect(service.get(ID)).rejects.toMatchObject({
      response: { error: { code: 'FEEDBACK_NOT_FOUND' } },
    });
  });

  it('rejects over the rate limit before touching the DB', async () => {
    limiter.tryConsume.mockReturnValue(false);

    const error = await service
      .unlock(ID, '1234', 'ip')
      .catch((caught: unknown) => caught);
    expect(error).toBeInstanceOf(ApiException);
    expect(error).toMatchObject({ status: HttpStatus.TOO_MANY_REQUESTS });
    expect(repository.findVisible).not.toHaveBeenCalled();
  });
});
