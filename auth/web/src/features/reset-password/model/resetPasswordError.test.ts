import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { resetPasswordErrorKey } from './resetPasswordError';

describe('resetPasswordErrorKey', () => {
  it.each([
    [new HttpError(400, 'x', { error: 'reset_link_invalid' }), 'errors.linkInvalid'],
    [new HttpError(400, 'x', { error: 'weak_password' }), 'errors.weakPassword'],
    [new HttpError(403, 'x', { error: 'sign_in_method_disabled' }), 'errors.methodDisabled'],
    [new HttpError(429, 'x', null), 'common:errors.tooManyAttempts'],
    [new HttpError(400, 'x', { error: 'invalid_credentials' }), 'errors.unknown'],
    [new Error('offline'), 'errors.unknown'],
  ])('maps %o to %s', (error, key) => {
    expect(resetPasswordErrorKey(error)).toBe(key);
  });
});
