import { HttpStatus, INestApplication, ValidationPipe } from '@nestjs/common';
import { Test } from '@nestjs/testing';
import request from 'supertest';
import type { App } from 'supertest/types';
import { ApiException } from '../../common/exceptions/api.exception';
import { ApiExceptionFilter } from '../../common/filters/api-exception.filter';
import { PrismaModule } from '../../database/prisma.module';
import { PrismaService } from '../../database/prisma.service';
import { NoticesModule } from './notices.module';
import { NoticesService } from './notices.service';

const TOKEN = 'n'.repeat(24) + 'o'.repeat(24);
const ID = '30000000-0000-4000-8000-000000000001';

// Built from the real NoticesModule so the guard, token and lockout come through the FeedbackModule export.
describe('Notices HTTP contract', () => {
  let app: INestApplication;
  const service = {
    list: jest.fn(),
    get: jest.fn(),
    listAll: jest.fn(),
    create: jest.fn(),
    update: jest.fn(),
    delete: jest.fn(),
  };
  const previousToken = process.env.FEEDBACK_ADMIN_TOKEN;

  beforeEach(async () => {
    process.env.FEEDBACK_ADMIN_TOKEN = TOKEN;
    const module = await Test.createTestingModule({
      imports: [PrismaModule, NoticesModule],
    })
      .overrideProvider(PrismaService)
      .useValue({})
      .overrideProvider(NoticesService)
      .useValue(service)
      .compile();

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

  afterAll(() => {
    if (previousToken === undefined) delete process.env.FEEDBACK_ADMIN_TOKEN;
    else process.env.FEEDBACK_ADMIN_TOKEN = previousToken;
  });

  const http = () => app.getHttpServer() as App;

  it('lists and opens notices without a token', async () => {
    const meta = { page: 1, limit: 1, total: 0, totalPages: 0 };
    service.list.mockResolvedValue({ data: [], meta });
    service.get.mockResolvedValue({ id: ID });

    await request(http())
      .get('/notices?limit=1')
      .expect(HttpStatus.OK)
      .expect({ success: true, data: [], meta });
    expect(service.list).toHaveBeenCalledWith({ limit: 1 });

    await request(http())
      .get(`/notices/${ID}`)
      .expect(HttpStatus.OK)
      .expect({ success: true, data: { id: ID } });

    await request(http())
      .get('/notices?limit=51')
      .expect(HttpStatus.UNPROCESSABLE_ENTITY);
  });

  it.each([
    ['no header', undefined],
    ['wrong token', `Bearer ${'c'.repeat(48)}`],
  ])('refuses %s on every admin route', async (_label, header) => {
    const server = http();
    const auth = (test: request.Test) =>
      header ? test.set('Authorization', header) : test;
    const requests = [
      () => auth(request(server).get('/admin/notices')),
      () =>
        auth(
          request(server)
            .post('/admin/notices')
            .send({ title: '점검 안내', body: '본문' }),
        ),
      () =>
        auth(
          request(server)
            .patch(`/admin/notices/${ID}`)
            .send({ isHidden: true }),
        ),
      () => auth(request(server).delete(`/admin/notices/${ID}`)),
    ];

    for (const send of requests) {
      const response = await send().expect(HttpStatus.UNAUTHORIZED);
      expect(response.body).toMatchObject({
        success: false,
        error: { code: 'ADMIN_UNAUTHORIZED' },
      });
    }
    expect(service.listAll).not.toHaveBeenCalled();
    expect(service.create).not.toHaveBeenCalled();
    expect(service.update).not.toHaveBeenCalled();
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('writes, edits and deletes with the token, without caching', async () => {
    const server = http();
    const auth = (test: request.Test) =>
      test.set('Authorization', `Bearer ${TOKEN}`);
    const meta = { page: 1, limit: 20, total: 0, totalPages: 0 };
    service.listAll.mockResolvedValue({ data: [], meta });
    service.create.mockResolvedValue({ id: ID });
    service.update.mockResolvedValue({ id: ID });
    service.delete.mockResolvedValue({ id: ID });

    const list = await auth(request(server).get('/admin/notices'))
      .expect(HttpStatus.OK)
      .expect({ success: true, data: [], meta });
    expect(list.headers['cache-control']).toBe('no-store');

    await auth(request(server).post('/admin/notices'))
      .send({ title: '  0.1.1 패치  ', body: '본문', isHidden: true })
      .expect(HttpStatus.CREATED)
      .expect({ success: true, data: { id: ID } });
    expect(service.create).toHaveBeenCalledWith({
      title: '0.1.1 패치',
      body: '본문',
      isHidden: true,
    });

    for (const bad of [
      { title: '가', body: '본문' },
      { title: '제목', body: '   ' },
      { title: '제목', body: 'x'.repeat(10001) },
      { title: '제목', body: '본문', isPinned: true },
    ]) {
      await auth(request(server).post('/admin/notices'))
        .send(bad)
        .expect(HttpStatus.UNPROCESSABLE_ENTITY);
    }

    await auth(request(server).patch(`/admin/notices/${ID}`))
      .send({ isHidden: false })
      .expect(HttpStatus.OK);
    expect(service.update).toHaveBeenCalledWith(ID, { isHidden: false });

    await auth(request(server).delete(`/admin/notices/${ID}`))
      .expect(HttpStatus.OK)
      .expect({ success: true, data: { id: ID } });
    expect(service.delete).toHaveBeenCalledWith(ID);
  });
});
