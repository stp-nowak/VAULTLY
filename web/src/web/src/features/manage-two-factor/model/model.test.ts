import { describe, expect, it } from 'vitest';

import type { TwoFactorStatus } from '@/domain/identity';
import { HttpError } from '@/shared/api';

import { groupKey, recoveryCodesText } from '../lib/recoveryCodesFile';
import { formatCountdown } from '../lib/useSecondsUntil';
import { methodRows, showsRecoveryCodes } from './methodRows';
import { promptInstruction } from './promptInstruction';
import { settingsErrorKey } from './settingsErrorKey';

const status: TwoFactorStatus = {
  availableMethods: ['authenticator', 'email'],
  canReplaceRecoveryCodes: true,
  defaultMethod: 'authenticator',
  enabledMethods: ['authenticator'],
  recoveryCodesLeft: 8,
};

describe('manage two-factor model', () => {
  it('lists every offered method with whether it is on and the default', () => {
    expect(methodRows(status)).toEqual([
      { isDefault: true, isOn: true, method: 'authenticator' },
      { isDefault: false, isOn: false, method: 'email' },
    ]);
  });

  it.each([
    [status, true],
    [{ ...status, canReplaceRecoveryCodes: false, recoveryCodesLeft: 0 }, false],
    [{ ...status, canReplaceRecoveryCodes: false, recoveryCodesLeft: 3 }, true],
    [{ ...status, enabledMethods: [] }, false],
  ])('shows recovery codes only while they matter (%#)', (value, shown) => {
    expect(showsRecoveryCodes(value)).toBe(shown);
  });

  it('tells what to type by prompt kind', () => {
    expect(promptInstruction({ destination: 'a***@x.com', kind: 'code_sent' })).toEqual({
      destination: 'a***@x.com',
      key: 'prompts.codeSent',
    });
    expect(promptInstruction({ kind: 'enter_generated_code' }).key).toBe('prompts.enterGeneratedCode');
    expect(promptInstruction({ key: 'K', keyUri: 'otpauth://x', kind: 'scan_qr_code' }).key).toBe('setup.enterCode');
  });

  it.each([
    ['invalid_code', 'errors.invalidCode'],
    ['too_many_attempts', 'errors.tooManyAttempts'],
    ['expired', 'errors.expired'],
  ])('explains the %s refusal', (error, key) => {
    expect(settingsErrorKey(new HttpError(400, error, { error }))).toBe(key);
  });

  it('falls back to a general message for other failures', () => {
    expect(settingsErrorKey(new Error('offline'))).toBe('errors.unknown');
  });

  it('writes the codes one per line under a header', () => {
    expect(recoveryCodesText('Header', ['AAAAA-11111', 'BBBBB-22222'])).toBe('Header\n\nAAAAA-11111\nBBBBB-22222\n');
  });

  it('groups a key in fours and formats a countdown', () => {
    expect(groupKey('JBSWY3DPEHPK3PXPA')).toBe('JBSW Y3DP EHPK 3PXP A');
    expect(formatCountdown(42)).toBe('0:42');
  });
});
