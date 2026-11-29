import { describe, expect, it } from 'vitest';

import type { TwoFactorChallenge } from '@/domain/authorization-request';
import { HttpError } from '@/shared/api';

import { resolveTwoFactorPageState } from './twoFactorPageState';

const challenge: TwoFactorChallenge = {
  activeMethod: 'authenticator',
  defaultMethod: 'authenticator',
  methods: ['authenticator'],
  prompt: { kind: 'enter_generated_code' },
  recoveryCodes: false,
  resendAvailableAt: null,
};

describe('resolveTwoFactorPageState', () => {
  it('needs a request', () => {
    expect(resolveTwoFactorPageState(false, { data: undefined, error: null, status: 'pending' })).toEqual({
      kind: 'invalid',
    });
  });

  it('waits while the challenge opens', () => {
    expect(resolveTwoFactorPageState(true, { data: undefined, error: null, status: 'pending' })).toEqual({
      kind: 'loading',
    });
  });

  it.each(['challenge_expired', 'request_expired'])('says the sign-in expired for %s', (code) => {
    expect(
      resolveTwoFactorPageState(true, {
        data: undefined,
        error: new HttpError(400, 'x', { error: code }),
        status: 'error',
      }),
    ).toEqual({ kind: 'expired' });
  });

  it('reports other failures as a load failure', () => {
    expect(resolveTwoFactorPageState(true, { data: undefined, error: new Error('offline'), status: 'error' })).toEqual({
      kind: 'loadFailed',
    });
  });

  it('shows the challenge', () => {
    expect(
      resolveTwoFactorPageState(true, { data: { challenge, kind: 'challenge' }, error: null, status: 'success' }),
    ).toEqual({ challenge, kind: 'ready' });
  });

  it('leaves for the app when the browser is trusted', () => {
    expect(
      resolveTwoFactorPageState(true, {
        data: { kind: 'redirect', url: 'https://app.test' },
        error: null,
        status: 'success',
      }),
    ).toEqual({ kind: 'redirecting' });
  });
});
