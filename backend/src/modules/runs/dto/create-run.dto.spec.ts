import 'reflect-metadata';
import { plainToInstance } from 'class-transformer';
import { validateSync } from 'class-validator';
import { RUN_ITEMS_MAX } from '../../../contracts/meta-progression';
import { CreateRunDto } from './create-run.dto';

describe('CreateRunDto', () => {
  const runWith = (
    itemCount: number,
    luck?: number,
    extra: Record<string, unknown> = {},
  ) =>
    plainToInstance(CreateRunDto, {
      clientRunId: '10000000-0000-4000-8000-000000000001',
      characterId: 'erpin',
      gameVersion: '0.1.0',
      startedAt: '2026-08-17T10:00:00.000Z',
      endedAt: '2026-08-17T10:10:00.000Z',
      playTime: 600,
      reachedFloor: 3,
      isCleared: true,
      killCount: 10,
      items: Array.from({ length: itemCount }, (_, index) => ({
        itemId: 'artifact-old-tree-dagger',
        floor: 1,
        order: index + 1,
        acquiredAt: '2026-08-17T10:01:00.000Z',
      })),
      ...(luck === undefined ? {} : { luck }),
      ...extra,
    });
  const errorsOf = (dto: CreateRunDto) =>
    validateSync(dto, { whitelist: true, forbidNonWhitelisted: true }).map(
      (error) => error.property,
    );

  it('accepts a long development Run up to the item cap', () => {
    expect(RUN_ITEMS_MAX).toBe(500);
    expect(errorsOf(runWith(211))).toEqual([]);
    expect(errorsOf(runWith(RUN_ITEMS_MAX))).toEqual([]);
    expect(errorsOf(runWith(RUN_ITEMS_MAX + 1))).toEqual(['items']);
  });

  it('accepts an optional integer luck (Luck-3)', () => {
    expect(errorsOf(runWith(0, -3))).toEqual([]);
    expect(errorsOf(runWith(0, 1.5))).toEqual(['luck']);
  });

  it('accepts an optional known difficulty ID (Diff-3)', () => {
    for (const difficulty of [
      'difficulty-butter',
      'difficulty-normal',
      'difficulty-kanna',
      '',
      null,
    ]) {
      expect(errorsOf(runWith(0, undefined, { difficulty }))).toEqual([]);
    }
    expect(errorsOf(runWith(0, undefined, { difficulty: 'easy' }))).toEqual([
      'difficulty',
    ]);
    expect(runWith(0, undefined, { difficulty: '' }).difficulty).toBeNull();
  });
});
