import { describe, expect, it } from 'vitest';

import { HttpError } from '@/shared/api';

import { en } from '../i18n/en';
import { twoFactorMethods } from '../model/twoFactor';
import { twoFactorSettingsErrorOf } from './twoFactorApi';
import {
  parseRecoveryCodes,
  parseTwoFactorConfirmation,
  parseTwoFactorPrompt,
  parseTwoFactorSetup,
  parseTwoFactorStatus,
} from './twoFactorParsers';

describe('two-step verification parsers', () => {
  it('leaves out methods this app does not know yet', () => {
    const status = parseTwoFactorStatus({
      availableMethods: ['authenticator', 'email', 'security_key'],
      defaultMethod: 'security_key',
      enabledMethods: ['security_key', 'email'],
      recoveryCodesLeft: 7,
      recoveryCodesMethod: 'security_key',
    });

    expect(status).toEqual({
      availableMethods: ['authenticator', 'email'],
      defaultMethod: null,
      enabledMethods: ['email'],
      recoveryCodesLeft: 7,
      recoveryCodesMethod: null,
    });
  });

  it.each([
    [{ kind: 'enter_generated_code' }, { kind: 'enter_generated_code' }],
    [
      { destination: 'a***@example.com', kind: 'code_sent' },
      { destination: 'a***@example.com', kind: 'code_sent' },
    ],
    [
      { destination: null, key: 'KEY', keyUri: 'otpauth://totp/x', kind: 'scan_qr_code' },
      { key: 'KEY', keyUri: 'otpauth://totp/x', kind: 'scan_qr_code' },
    ],
  ])('reads the %o prompt', (value, prompt) => {
    expect(parseTwoFactorPrompt(value)).toEqual(prompt);
  });

  it('refuses a prompt kind it cannot render', () => {
    expect(() => parseTwoFactorPrompt({ kind: 'tap_your_key' })).toThrow();
  });

  it('reads when a new code may be sent', () => {
    const setup = parseTwoFactorSetup({
      prompt: { destination: 'a***@example.com', kind: 'code_sent' },
      resendAvailableAt: '2026-11-29T12:01:00Z',
    });

    expect(setup.resendAvailableAt).toEqual(new Date('2026-11-29T12:01:00Z'));
  });

  it('refuses a confirmation on a method this app does not know', () => {
    expect(() =>
      parseTwoFactorConfirmation({
        activeMethod: 'security_key',
        methods: ['security_key'],
        prompt: { kind: 'enter_generated_code' },
        recoveryCodes: false,
        resendAvailableAt: null,
      }),
    ).toThrow();
  });

  it('reads recovery codes from either answer', () => {
    expect(parseRecoveryCodes({ recoveryCodes: ['A', 'B'] }, 'recoveryCodes')).toEqual(['A', 'B']);
    expect(parseRecoveryCodes({ recoveryCodes: null }, 'recoveryCodes')).toEqual([]);
    expect(parseRecoveryCodes({ codes: ['C'] }, 'codes')).toEqual(['C']);
  });

  it('names every method', () => {
    for (const method of twoFactorMethods) {
      expect(en.twoFactorMethods[method]).toEqual({
        description: expect.any(String),
        label: expect.any(String),
        source: expect.any(String),
      });
    }
  });

  it('reads the refusal of a settings call', () => {
    expect(twoFactorSettingsErrorOf(new HttpError(400, 'invalid_code', { error: 'invalid_code' }))).toBe(
      'invalid_code',
    );
    expect(twoFactorSettingsErrorOf(new HttpError(400, 'something_else', null))).toBeNull();
    expect(twoFactorSettingsErrorOf(new HttpError(500, 'invalid_code', null))).toBeNull();
    expect(twoFactorSettingsErrorOf(new Error('offline'))).toBeNull();
  });
});
