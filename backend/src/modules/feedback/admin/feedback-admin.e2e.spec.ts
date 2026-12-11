import { HttpStatus, INestApplication, ValidationPipe } from '@nestjs/common';
import { Test } from '@nestjs/testing';
import request from 'supertest';
import type { App } from 'supertest/types';
import { ApiException } from '../../../common/exceptions/api.exception';
import { ApiExceptionFilter } from '../../../common/filters/api-exception.filter';
import { FeedbackRateLimiter } from '../feedback-rate-limiter';
import { FeedbackAdminController } from './feedback-admin.controller';
import {
  FEEDBACK_ADMIN_TOKEN,
  FeedbackAdminGuard,
  readFeedbackAdminToken,
} from './feedback-admin.guard';
import { FeedbackAdminService } from './feedback-admin.service';

const TOKEN = 'a'.repeat(24) + 'b'.repeat(24);
const ID = '20000000-0000-4000-8000-000000000001';

describe('Feedback admin HTTP contract', () => {
  let app: INestApplication;
  let limiter: FeedbackRateLimiter;
  const service = { list: jest.fn(), setHidden: jest.fn(), delete: jest.fn() };

  async function start(token: string | null) {
    limiter = new FeedbackRateLimiter();
    const module = await Test.createTestingModule({
      controllers: [FeedbackAdminController],
      providers: [
        { provide: FeedbackAdminService, useValue: service },
        { provide: FeedbackRateLimiter, useValue: limiter },
        { provide: FEEDBACK_ADMIN_TOKEN, useValue: token },
        FeedbackAdminGuard,
      ],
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
  }

  const http = () => app.getHttpServer() as App;

  afterEach(async () => {
    jest.resetAllMocks();
    await app.close();
  });

  it.each([
    ['no header', undefined],
    ['wrong token', `Bearer ${'c'.repeat(48)}`],
    ['token without Bearer', TOKEN],
    ['token prefix', `Bearer ${TOKEN.slice(0, 47)}`],
  ])('refuses %s on every route', async (_label, header) => {
    await start(TOKEN);
    const server = http();
    const auth = (test: request.Test) =>
      header ? test.set('Authorization', header) : test;
    // Built one at a time: supertest closes its ephemeral listener when a request ends.
    const requests = [
      () => auth(request(server).get('/admin/feedback')),
      () =>
        auth(
          request(server)
            .patch(`/admin/feedback/${ID}`)
            .send({ isHidden: true }),
        ),
      () => auth(request(server).delete(`/admin/feedback/${ID}`)),
    ];

    for (const send of requests) {
      const response = await send().expect(HttpStatus.UNAUTHORIZED);
      expect(response.body).toMatchObject({
        success: false,
        error: { code: 'ADMIN_UNAUTHORIZED' },
      });
    }
    expect(service.list).not.toHaveBeenCalled();
    expect(service.setHidden).not.toHaveBeenCalled();
    expect(service.delete).not.toHaveBeenCalled();
  });

  it('is off when no token is configured', async () => {
    await start(null);
    await request(http())
      .get('/admin/feedback')
      .set('Authorization', 'Bearer ')
      .expect(HttpStatus.SERVICE_UNAVAILABLE);
    expect(service.list).not.toHaveBeenCalled();
  });

  it('locks a client out after repeated wrong tokens, even with the right one', async () => {
    await start(TOKEN);
    const server = http();
    for (let index = 0; index < 10; index += 1) {
      await request(server)
        .get('/admin/feedback')
        .set('Authorization', `Bearer wrong-${index}`)
        .expect(HttpStatus.UNAUTHORIZED);
    }
    await request(server)
      .get('/admin/feedback')
      .set('Authorization', `Bearer ${TOKEN}`)
      .expect(HttpStatus.TOO_MANY_REQUESTS);
    expect(service.list).not.toHaveBeenCalled();
  });

  it('lists every post, hides and deletes with the token, without caching', async () => {
    await start(TOKEN);
    const server = http();
    const meta = { page: 1, limit: 20, total: 0, totalPages: 0 };
    service.list.mockResolvedValue({ data: [], meta });
    service.setHidden.mockResolvedValue({ id: ID, isHidden: true });
    service.delete.mockResolvedValue({ id: ID });

    const list = await request(server)
      .get('/admin/feedback?kind=BUG&page=1')
      .set('Authorization', `Bearer ${TOKEN}`)
      .expect(HttpStatus.OK)
      .expect({ success: true, data: [], meta });
    expect(list.headers['cache-control']).toBe('no-store');
    expect(service.list).toHaveBeenCalledWith({ kind: 'BUG', page: 1 });

    await request(server)
      .patch(`/admin/feedback/${ID}`)
      .set('Authorization', `Bearer ${TOKEN}`)
      .send({ isHidden: true })
      .expect(HttpStatus.OK)
      .expect({ success: true, data: { id: ID, isHidden: true } });
    expect(service.setHidden).toHaveBeenCalledWith(ID, true);

    await request(server)
      .patch(`/admin/feedback/${ID}`)
      .set('Authorization', `Bearer ${TOKEN}`)
      .send({ isHidden: 'yes' })
      .expect(HttpStatus.UNPROCESSABLE_ENTITY);

    await request(server)
      .delete(`/admin/feedback/${ID}`)
      .set('Authorization', `Bearer ${TOKEN}`)
      .expect(HttpStatus.OK)
      .expect({ success: true, data: { id: ID } });
    expect(service.delete).toHaveBeenCalledWith(ID);
  });
});

describe('readFeedbackAdminToken', () => {
  it('is off when unset or blank and refuses a short token', () => {
    expect(readFeedbackAdminToken({})).toBeNull();
    expect(readFeedbackAdminToken({ FEEDBACK_ADMIN_TOKEN: '  ' })).toBeNull();
    expect(() =>
      readFeedbackAdminToken({ FEEDBACK_ADMIN_TOKEN: 'short' }),
    ).toThrow('FEEDBACK_ADMIN_TOKEN');
    expect(readFeedbackAdminToken({ FEEDBACK_ADMIN_TOKEN: ` ${TOKEN} ` })).toBe(
      TOKEN,
    );
  });
});
