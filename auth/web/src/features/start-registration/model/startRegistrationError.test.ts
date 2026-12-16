import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { startRegistrationErrorKey } from './startRegistrationError';

describe('startRegistrationErrorKey', () => {
  it.each([
    [new HttpError(400, 'x', { error: 'captcha_failed' }), 'errors.captchaFailed'],
    [new HttpError(400, 'x', { error: 'invalid_input' }), 'errors.invalidEmail'],
    [new HttpError(429, 'x', null), 'common:errors.tooManyAttempts'],
    [new HttpError(400, 'x', { error: 'request_expired' }), 'domain/authorization-request:invalidLink'],
    [new HttpError(403, 'x', { error: 'sign_in_method_disabled' }), 'errors.methodDisabled'],
    [new Error('offline'), 'errors.unknown'],
  ])('maps %o to %s', (error, key) => {
    expect(startRegistrationErrorKey(error)).toBe(key);
  });
});
