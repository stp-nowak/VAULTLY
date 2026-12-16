import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { completeRegistrationErrorKey } from './completeRegistrationError';

describe('completeRegistrationErrorKey', () => {
  it.each([
    [new HttpError(400, 'x', { error: 'registration_link_invalid' }), 'errors.linkInvalid'],
    [new HttpError(400, 'x', { error: 'weak_password' }), 'errors.weakPassword'],
    [new HttpError(400, 'x', { error: 'invalid_input' }), 'errors.invalidName'],
    [new HttpError(429, 'x', null), 'common:errors.tooManyAttempts'],
    [new HttpError(403, 'x', { error: 'sign_in_method_disabled' }), 'errors.methodDisabled'],
    [new Error('offline'), 'errors.unknown'],
  ])('maps %o to %s', (error, key) => {
    expect(completeRegistrationErrorKey(error)).toBe(key);
  });
});
