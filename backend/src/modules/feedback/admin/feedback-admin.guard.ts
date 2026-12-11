import {
  CanActivate,
  ExecutionContext,
  HttpStatus,
  Inject,
  Injectable,
} from '@nestjs/common';
import { createHash, timingSafeEqual } from 'node:crypto';
import type { Request } from 'express';
import { ApiException } from '../../../common/exceptions/api.exception';
import { FeedbackRateLimiter } from '../feedback-rate-limiter';

// The developer's secret for the feedback admin screen. There are no accounts, so one long random token in the API's
// environment (never in the Web build) stands in for a login.
export const FEEDBACK_ADMIN_TOKEN = Symbol('FEEDBACK_ADMIN_TOKEN');
export const FEEDBACK_ADMIN_TOKEN_MIN_LENGTH = 32;

// Unset means the admin API is off. A short token is a setup mistake, so the API refuses to start.
export function readFeedbackAdminToken(env: NodeJS.ProcessEnv): string | null {
  const token = env.FEEDBACK_ADMIN_TOKEN?.trim();
  if (!token) return null;
  if (token.length < FEEDBACK_ADMIN_TOKEN_MIN_LENGTH) {
    throw new Error(
      `FEEDBACK_ADMIN_TOKEN은 ${FEEDBACK_ADMIN_TOKEN_MIN_LENGTH}자 이상이어야 합니다.`,
    );
  }
  return token;
}

// Hashing first gives both sides the same length, so the comparison takes the same time whatever was sent.
export function adminTokenMatches(given: string, expected: string): boolean {
  const digest = (value: string) => createHash('sha256').update(value).digest();
  return timingSafeEqual(digest(given), digest(expected));
}

@Injectable()
export class FeedbackAdminGuard implements CanActivate {
  constructor(
    @Inject(FEEDBACK_ADMIN_TOKEN) private readonly token: string | null,
    private readonly rateLimiter: FeedbackRateLimiter,
  ) {}

  canActivate(context: ExecutionContext): boolean {
    if (!this.token) {
      throw new ApiException(
        HttpStatus.SERVICE_UNAVAILABLE,
        'ADMIN_DISABLED',
        '관리 기능이 꺼져 있습니다.',
      );
    }

    const request = context.switchToHttp().getRequest<Request>();
    const clientKey = request.ip ?? 'unknown';
    if (this.rateLimiter.isBlocked('adminFailure', clientKey)) {
      throw rateLimited();
    }

    const header = request.headers.authorization;
    const given =
      typeof header === 'string' && header.startsWith('Bearer ')
        ? header.slice('Bearer '.length).trim()
        : '';
    if (!given || !adminTokenMatches(given, this.token)) {
      if (!this.rateLimiter.tryConsume('adminFailure', clientKey)) {
        throw rateLimited();
      }
      throw new ApiException(
        HttpStatus.UNAUTHORIZED,
        'ADMIN_UNAUTHORIZED',
        '관리자 토큰이 맞지 않습니다.',
      );
    }
    return true;
  }
}

function rateLimited() {
  return new ApiException(
    HttpStatus.TOO_MANY_REQUESTS,
    'RATE_LIMITED',
    '요청이 너무 많습니다. 잠시 후 다시 시도해 주세요.',
  );
}
