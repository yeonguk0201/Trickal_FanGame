jest.mock('../../../database/prisma.service', () => ({
  PrismaService: class PrismaService {},
}));

import { FeedbackRepository } from '../feedback.repository';
import { FeedbackAdminService } from './feedback-admin.service';

const ID = '20000000-0000-4000-8000-000000000001';

describe('FeedbackAdminService', () => {
  const repository = {
    listAll: jest.fn(),
    setHidden: jest.fn(),
    delete: jest.fn(),
  };
  const service = new FeedbackAdminService(
    repository as unknown as FeedbackRepository,
  );

  afterEach(() => jest.resetAllMocks());

  it('lists private and hidden posts with their body but never the password hash', async () => {
    repository.listAll.mockResolvedValue({
      posts: [
        {
          id: ID,
          kind: 'BUG',
          title: '<script>console.log(1)</script>',
          body: '<img src="/" onerror="console.log(1)">',
          isPrivate: true,
          isHidden: true,
          passwordHash: 'scrypt$secret',
          nickname: null,
          gameVersion: null,
          createdAt: new Date('2026-12-11T00:00:00.000Z'),
        },
      ],
      total: 21,
    });

    const result = await service.list({ page: 2 });

    expect(repository.listAll).toHaveBeenCalledWith(undefined, 2, 20);
    expect(result.meta).toEqual({
      page: 2,
      limit: 20,
      total: 21,
      totalPages: 2,
    });
    expect(result.data[0]).toMatchObject({
      title: '<script>console.log(1)</script>',
      isPrivate: true,
      isHidden: true,
    });
    expect(JSON.stringify(result)).not.toContain('scrypt');
  });

  it('answers 404 for a missing or malformed id without touching the DB for the latter', async () => {
    repository.delete.mockResolvedValue(false);
    repository.setHidden.mockResolvedValue(false);

    await expect(service.delete(ID)).rejects.toMatchObject({ status: 404 });
    await expect(service.setHidden(ID, true)).rejects.toMatchObject({
      status: 404,
    });
    await expect(service.delete('not-a-uuid')).rejects.toMatchObject({
      status: 404,
    });
    expect(repository.delete).toHaveBeenCalledTimes(1);
  });

  it('hides and deletes an existing post', async () => {
    repository.setHidden.mockResolvedValue(true);
    repository.delete.mockResolvedValue(true);

    await expect(service.setHidden(ID, true)).resolves.toEqual({
      id: ID,
      isHidden: true,
    });
    await expect(service.delete(ID)).resolves.toEqual({ id: ID });
    expect(repository.delete).toHaveBeenCalledWith(ID);
  });
});
