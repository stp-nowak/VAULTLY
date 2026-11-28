import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { requestResetErrorKey } from './requestResetError';

describe('requestResetErrorKey', () => {
  it.each([
    [new HttpError(400, 'x', { error: 'invalid_input' }), 'errors.invalidEmail'],
    [new HttpError(403, 'x', { error: 'sign_in_method_disabled' }), 'errors.methodDisabled'],
    [new HttpError(429, 'x', null), 'common:errors.tooManyAttempts'],
    [new HttpError(500, 'x', null), 'errors.unknown'],
    [new Error('offline'), 'errors.unknown'],
  ])('maps %o to %s', (error, key) => {
    expect(requestResetErrorKey(error)).toBe(key);
  });
});
