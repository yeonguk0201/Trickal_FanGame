import { Injectable } from '@nestjs/common';

export type FeedbackAction = 'write' | 'password' | 'adminFailure';

// Per-IP sliding windows, kept in memory. The API runs as one instance, so this is enough for the beta; a restart
// only resets the counters.
const RULES: Record<FeedbackAction, { limit: number; windowMs: number }[]> = {
  // A writer can post a few in a row, but not flood the board.
  write: [
    { limit: 3, windowMs: 60_000 },
    { limit: 20, windowMs: 60 * 60_000 },
  ],
  // Opening a private post or deleting: enough for typos, too few to guess passwords.
  password: [{ limit: 10, windowMs: 10 * 60_000 }],
  // Wrong admin tokens only: a client that keeps guessing is shut out for a while, the developer is not.
  adminFailure: [{ limit: 10, windowMs: 15 * 60_000 }],
};

const MAX_KEYS = 10_000;

@Injectable()
export class FeedbackRateLimiter {
  private readonly hits = new Map<string, number[]>();

  // Replaced in tests.
  now: () => number = () => Date.now();

  // Records the attempt and returns false when it is over a limit.
  tryConsume(action: FeedbackAction, clientKey: string): boolean {
    const key = `${action}:${clientKey}`;
    const now = this.now();
    const { recent, blocked } = this.check(action, key, now);
    if (!blocked) recent.push(now);
    this.hits.delete(key);
    this.hits.set(key, recent);
    this.prune();
    return !blocked;
  }

  // True when the next attempt would be refused. Records nothing.
  isBlocked(action: FeedbackAction, clientKey: string): boolean {
    return this.check(action, `${action}:${clientKey}`, this.now()).blocked;
  }

  private check(action: FeedbackAction, key: string, now: number) {
    const rules = RULES[action];
    const longest = Math.max(...rules.map((rule) => rule.windowMs));
    const recent = (this.hits.get(key) ?? []).filter(
      (time) => now - time < longest,
    );
    const blocked = rules.some(
      (rule) =>
        recent.filter((time) => now - time < rule.windowMs).length >=
        rule.limit,
    );
    return { recent, blocked };
  }

  private prune() {
    // Map keeps insertion order and keys are re-inserted on use, so the first keys are the least recently used.
    for (const key of this.hits.keys()) {
      if (this.hits.size <= MAX_KEYS) break;
      this.hits.delete(key);
    }
  }
}
