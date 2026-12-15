import { RankingsService } from './rankings.service';
import { RankingType } from './dto/get-rankings-query.dto';

describe('RankingsService', () => {
  it('paginates after globally sorting and preserves global rank numbers', async () => {
    const repository = {
      loadCatalog: jest.fn().mockResolvedValue({
        users: [],
        characters: [],
        items: [],
        runs: [
          makeRun('run-a', 'user-a', 'alpha', 3, 600),
          makeRun('run-b', 'user-b', 'beta', 2, 500),
        ],
      }),
    };
    const service = new RankingsService(repository as never);

    await expect(
      service.getRankings({
        type: RankingType.HIGHEST_FLOOR,
        page: 2,
        limit: 1,
      }),
    ).resolves.toEqual({
      data: [expect.objectContaining({ rank: 2, runId: 'run-b' })],
      meta: {
        type: RankingType.HIGHEST_FLOOR,
        difficulty: 'difficulty-normal',
        page: 2,
        limit: 1,
        total: 2,
        totalPages: 2,
      },
    });
  });

  it('ranks only the requested difficulty and defaults to normal (D9)', async () => {
    const repository = {
      loadCatalog: jest.fn().mockResolvedValue({
        users: [],
        characters: [],
        items: [],
        runs: [
          makeRun('run-a', 'user-a', 'alpha', 3, 600, 'difficulty-butter'),
          makeRun('run-b', 'user-b', 'beta', 2, 500),
          makeRun('run-c', 'user-c', 'gamma', 1, 400, 'difficulty-kanna'),
        ],
      }),
    };
    const service = new RankingsService(repository as never);

    const normal = await service.getRankings({});
    expect(normal.meta).toEqual(
      expect.objectContaining({ difficulty: 'difficulty-normal', total: 1 }),
    );
    expect(normal.data).toEqual([
      expect.objectContaining({ rank: 1, runId: 'run-b' }),
    ]);

    const butter = await service.getRankings({
      difficulty: 'difficulty-butter',
    });
    expect(butter.data).toEqual([
      expect.objectContaining({ rank: 1, runId: 'run-a' }),
    ]);

    const kannaClears = await service.getRankings({
      type: RankingType.MOST_CLEARS,
      difficulty: 'difficulty-kanna',
    });
    expect(kannaClears.data).toEqual([
      expect.objectContaining({ rank: 1, nickname: 'gamma', clears: 1 }),
    ]);
  });
});

function makeRun(
  id: string,
  userId: string,
  nickname: string,
  reachedFloor: number,
  playTime: number,
  difficulty = 'difficulty-normal',
) {
  return {
    id,
    userId,
    nickname,
    characterId: 'erpin',
    characterName: '에르핀',
    playTime,
    reachedFloor,
    isCleared: true,
    endedAt: new Date('2026-09-01T00:00:00.000Z'),
    difficulty,
    itemIds: [],
  };
}
