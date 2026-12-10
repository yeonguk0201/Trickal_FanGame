import { FeedbackRateLimiter } from './feedback-rate-limiter';

describe('FeedbackRateLimiter', () => {
  let now: number;
  let limiter: FeedbackRateLimiter;

  beforeEach(() => {
    now = 1_000_000;
    limiter = new FeedbackRateLimiter();
    limiter.now = () => now;
  });

  it('allows three posts a minute per client and frees the slot after the window', () => {
    expect([1, 2, 3].map(() => limiter.tryConsume('write', 'a'))).toEqual([
      true,
      true,
      true,
    ]);
    expect(limiter.tryConsume('write', 'a')).toBe(false);
    expect(limiter.tryConsume('write', 'b')).toBe(true);

    now += 60_000;
    expect(limiter.tryConsume('write', 'a')).toBe(true);
  });

  it('caps posts per hour even when spread out', () => {
    for (let index = 0; index < 20; index += 1) {
      expect(limiter.tryConsume('write', 'a')).toBe(true);
      now += 61_000;
    }
    expect(limiter.tryConsume('write', 'a')).toBe(false);
  });

  it('limits password attempts separately from writing', () => {
    for (let index = 0; index < 10; index += 1) {
      expect(limiter.tryConsume('password', 'a')).toBe(true);
    }
    expect(limiter.tryConsume('password', 'a')).toBe(false);
    expect(limiter.tryConsume('write', 'a')).toBe(true);
  });
});
