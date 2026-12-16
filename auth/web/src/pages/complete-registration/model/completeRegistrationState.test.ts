import { describe, expect, it } from 'vitest';

import { resolveCompleteRegistrationState } from './completeRegistrationState';

const registration = { email: 'ada@example.com' };

describe('resolveCompleteRegistrationState', () => {
  it('shows the form for a link that still works', () => {
    expect(resolveCompleteRegistrationState(true, { data: registration, status: 'success' })).toEqual({
      kind: 'ready',
      registration,
    });
  });

  it.each([
    [false, undefined, 'pending', 'invalid'],
    [true, null, 'success', 'invalid'],
    [true, undefined, 'pending', 'loading'],
    [true, undefined, 'error', 'loadFailed'],
  ] as const)('with a token %s, data %s and status %s shows %s', (hasToken, data, status, kind) => {
    expect(resolveCompleteRegistrationState(hasToken, { data, status })).toEqual({ kind });
  });
});
