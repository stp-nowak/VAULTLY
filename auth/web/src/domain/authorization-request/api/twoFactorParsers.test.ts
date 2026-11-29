import { describe, expect, it } from 'vitest';

import { parseOpenedTwoFactorChallenge, parseSignInOutcome, parseTwoFactorChallenge } from './twoFactorParsers';

const challenge = {
  activeMethod: 'email',
  defaultMethod: 'authenticator',
  methods: ['authenticator', 'email'],
  prompt: { destination: 'a***@example.com', kind: 'code_sent' },
  recoveryCodes: true,
  resendAvailableAt: '2025-01-01T12:01:00Z',
};

describe('parseTwoFactorChallenge', () => {
  it('reads the challenge', () => {
    expect(parseTwoFactorChallenge(challenge)).toEqual({
      activeMethod: 'email',
      defaultMethod: 'authenticator',
      methods: ['authenticator', 'email'],
      prompt: { destination: 'a***@example.com', kind: 'code_sent' },
      recoveryCodes: true,
      resendAvailableAt: new Date('2025-01-01T12:01:00Z'),
    });
  });

  it('leaves out methods this UI does not know yet', () => {
    expect(parseTwoFactorChallenge({ ...challenge, methods: ['email', 'security_key'] }).methods).toEqual(['email']);
  });

  it('refuses an active method it cannot show', () => {
    expect(() => parseTwoFactorChallenge({ ...challenge, activeMethod: 'security_key' })).toThrow();
  });

  it('refuses a prompt of an unknown kind', () => {
    expect(() => parseTwoFactorChallenge({ ...challenge, prompt: { kind: 'tap_your_key' } })).toThrow();
  });
});

describe('parseOpenedTwoFactorChallenge', () => {
  it('finishes the sign-in on a trusted browser', () => {
    expect(parseOpenedTwoFactorChallenge({ redirectUrl: 'https://app.test/cb' })).toEqual({
      kind: 'redirect',
      url: 'https://app.test/cb',
    });
  });

  it('refuses a redirect that is not http(s)', () => {
    expect(() => parseOpenedTwoFactorChallenge({ redirectUrl: 'javascript:alert(1)' })).toThrow();
  });
});

describe('parseSignInOutcome', () => {
  it('goes on to the two-factor step', () => {
    expect(parseSignInOutcome({ twoFactorRequired: true })).toEqual({ kind: 'two_factor' });
  });

  it('goes on to the app', () => {
    expect(parseSignInOutcome({ redirectUrl: 'https://app.test/cb' })).toEqual({
      kind: 'redirect',
      url: 'https://app.test/cb',
    });
  });
});
