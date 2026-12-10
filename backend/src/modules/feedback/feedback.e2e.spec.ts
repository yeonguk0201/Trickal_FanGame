import { HttpStatus, INestApplication, ValidationPipe } from '@nestjs/common';
import { Test } from '@nestjs/testing';
import request from 'supertest';
import { ApiException } from '../../common/exceptions/api.exception';
import { ApiExceptionFilter } from '../../common/filters/api-exception.filter';
import { FeedbackController } from './feedback.controller';
import { FeedbackService } from './feedback.service';

describe('Feedback HTTP contract', () => {
  let app: INestApplication;
  const service = {
    list: jest.fn(),
    create: jest.fn(),
    get: jest.fn(),
    unlock: jest.fn(),
    delete: jest.fn(),
  };
  const valid = {
    kind: 'BALANCE',
    title: '  크레용사용 돌진이 아파요  ',
    body: '2페이즈 돌진 피해가 커요.',
    isPrivate: false,
    password: '1234',
    nickname: '   ',
  };

  beforeEach(async () => {
    const module = await Test.createTestingModule({
      controllers: [FeedbackController],
      providers: [{ provide: FeedbackService, useValue: service }],
    }).compile();

    app = module.createNestApplication();
    app.useGlobalFilters(new ApiExceptionFilter());
    app.useGlobalPipes(
      new ValidationPipe({
        transform: true,
        whitelist: true,
        forbidNonWhitelisted: true,
        exceptionFactory: () =>
          new ApiException(
            HttpStatus.UNPROCESSABLE_ENTITY,
            'VALIDATION_ERROR',
            '요청 데이터가 유효하지 않습니다.',
          ),
      }),
    );
    await app.init();
  });

  afterEach(async () => {
    jest.resetAllMocks();
    await app.close();
  });

  it('creates a post with trimmed text and a blank nickname dropped', async () => {
    service.create.mockResolvedValue({ id: 'id' });

    await request(app.getHttpServer())
      .post('/feedback')
      .send(valid)
      .expect(HttpStatus.CREATED)
      .expect({ success: true, data: { id: 'id' } });

    const [dto] = service.create.mock.calls[0] as [Record<string, unknown>];
    expect(dto.title).toBe('크레용사용 돌진이 아파요');
    expect(dto.nickname).toBeUndefined();
  });

  it.each([
    ['unknown kind', { kind: 'PRAISE' }],
    ['short title', { title: 'a' }],
    ['long body', { body: 'a'.repeat(3001) }],
    ['short password', { password: '123' }],
    ['string visibility', { isPrivate: 'true' }],
    ['extra field', { isHidden: true }],
  ])('rejects %s', async (_label, patch) => {
    await request(app.getHttpServer())
      .post('/feedback')
      .send({ ...valid, ...patch })
      .expect(HttpStatus.UNPROCESSABLE_ENTITY);
    expect(service.create).not.toHaveBeenCalled();
  });

  it('lists with kind and paging', async () => {
    const meta = { page: 2, limit: 10, total: 11, totalPages: 2 };
    service.list.mockResolvedValue({ data: [], meta });

    await request(app.getHttpServer())
      .get('/feedback?kind=BUG&page=2&limit=10')
      .expect(HttpStatus.OK)
      .expect({ success: true, data: [], meta });
    expect(service.list).toHaveBeenCalledWith({
      kind: 'BUG',
      page: 2,
      limit: 10,
    });
  });

  it('unlocks and deletes with the password in the body', async () => {
    service.unlock.mockResolvedValue({ id: 'id' });
    service.delete.mockResolvedValue({ id: 'id' });

    await request(app.getHttpServer())
      .post('/feedback/id/unlock')
      .send({ password: '1234' })
      .expect(HttpStatus.OK);
    await request(app.getHttpServer())
      .delete('/feedback/id')
      .send({ password: '1234' })
      .expect(HttpStatus.OK)
      .expect({ success: true, data: { id: 'id' } });
    expect(service.delete).toHaveBeenCalledWith(
      'id',
      '1234',
      expect.any(String),
    );

    await request(app.getHttpServer())
      .delete('/feedback/id')
      .send({})
      .expect(HttpStatus.UNPROCESSABLE_ENTITY);
  });
});
