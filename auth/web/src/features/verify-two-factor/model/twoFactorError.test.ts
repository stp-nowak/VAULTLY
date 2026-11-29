import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { twoFactorErrorKey } from './twoFactorError';

describe('twoFactorErrorKey', () => {
  it.each([
    [new HttpError(400, 'x', { error: 'invalid_code' }), 'errors.invalidCode'],
    [new HttpError(400, 'x', { error: 'challenge_expired' }), 'errors.expired'],
    [new HttpError(400, 'x', { error: 'request_expired' }), 'domain/authorization-request:invalidLink'],
    [new HttpError(400, 'x', { error: 'resend_too_soon' }), 'errors.resendTooSoon'],
    [new HttpError(400, 'x', { error: 'two_factor_method_not_enabled' }), 'errors.methodUnavailable'],
    [new HttpError(429, 'x', null), 'common:errors.tooManyAttempts'],
    [new Error('offline'), 'errors.unknown'],
  ])('maps %o to %s', (error, key) => {
    expect(twoFactorErrorKey(error)).toBe(key);
  });
});
