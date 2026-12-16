jest.mock('../../database/prisma.service', () => ({
  PrismaService: class PrismaService {},
}));

import { NoticesRepository } from './notices.repository';
import { NoticesService } from './notices.service';

const ID = '30000000-0000-4000-8000-000000000001';
const NOTICE = {
  id: ID,
  title: '0.1.1 패치 안내',
  body: '버터 난이도가 생겼어요.',
  isHidden: false,
  createdAt: new Date('2026-12-17T00:00:00.000Z'),
  updatedAt: new Date('2026-12-17T01:00:00.000Z'),
};

describe('NoticesService', () => {
  const repository = {
    list: jest.fn(),
    findVisible: jest.fn(),
    create: jest.fn(),
    update: jest.fn(),
    delete: jest.fn(),
  };
  const service = new NoticesService(
    repository as unknown as NoticesRepository,
  );

  afterEach(() => jest.resetAllMocks());

  it('lists visible notices as title and date only', async () => {
    repository.list.mockResolvedValue({ notices: [NOTICE], total: 21 });

    const result = await service.list({ page: 2 });

    expect(repository.list).toHaveBeenCalledWith(false, 2, 20);
    expect(result).toEqual({
      data: [
        { id: ID, title: NOTICE.title, createdAt: '2026-12-17T00:00:00.000Z' },
      ],
      meta: { page: 2, limit: 20, total: 21, totalPages: 2 },
    });
  });

  it('opens only visible notices and answers 404 otherwise', async () => {
    repository.findVisible.mockResolvedValueOnce(NOTICE);
    await expect(service.get(ID)).resolves.toEqual({
      id: ID,
      title: NOTICE.title,
      body: NOTICE.body,
      createdAt: '2026-12-17T00:00:00.000Z',
      updatedAt: '2026-12-17T01:00:00.000Z',
    });

    repository.findVisible.mockResolvedValueOnce(null);
    await expect(service.get(ID)).rejects.toMatchObject({
      status: 404,
    });
    await expect(service.get('not-a-uuid')).rejects.toMatchObject({
      status: 404,
    });
    expect(repository.findVisible).toHaveBeenCalledTimes(2);
  });

  it('lists every notice for the admin with the hidden flag', async () => {
    repository.list.mockResolvedValue({
      notices: [{ ...NOTICE, isHidden: true }],
      total: 1,
    });

    const result = await service.listAll({});

    expect(repository.list).toHaveBeenCalledWith(true, 1, 20);
    expect(result.data[0]).toMatchObject({ body: NOTICE.body, isHidden: true });
  });

  it('publishes by default and changes only the fields sent', async () => {
    repository.create.mockResolvedValue(NOTICE);
    await service.create({ title: NOTICE.title, body: NOTICE.body });
    expect(repository.create).toHaveBeenCalledWith({
      title: NOTICE.title,
      body: NOTICE.body,
      isHidden: false,
    });

    repository.update.mockResolvedValue({ ...NOTICE, isHidden: true });
    await expect(service.update(ID, { isHidden: true })).resolves.toMatchObject(
      { isHidden: true },
    );
    expect(repository.update).toHaveBeenCalledWith(ID, { isHidden: true });
  });

  it('answers 404 for a missing or malformed id without touching the DB for the latter', async () => {
    repository.update.mockResolvedValue(null);
    repository.delete.mockResolvedValue(false);

    await expect(service.update(ID, { title: '제목' })).rejects.toMatchObject({
      status: 404,
    });
    await expect(service.delete(ID)).rejects.toMatchObject({
      status: 404,
    });
    await expect(service.delete('x')).rejects.toMatchObject({
      status: 404,
    });
    expect(repository.delete).toHaveBeenCalledTimes(1);
  });
});
