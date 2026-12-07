import {
  hashFeedbackPassword,
  verifyFeedbackPassword,
} from './feedback-password';

describe('feedback password', () => {
  it('stores a salted hash and verifies only the same password', async () => {
    const first = await hashFeedbackPassword('1234');
    const second = await hashFeedbackPassword('1234');

    expect(first).toMatch(/^scrypt\$/);
    expect(first).not.toContain('1234');
    expect(first).not.toBe(second);
    await expect(verifyFeedbackPassword('1234', first)).resolves.toBe(true);
    await expect(verifyFeedbackPassword('12345', first)).resolves.toBe(false);
  });

  it('rejects a malformed stored value', async () => {
    await expect(verifyFeedbackPassword('1234', 'plain')).resolves.toBe(false);
  });
});
