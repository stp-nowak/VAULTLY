import {
  twoFactorMethods,
  type OpenedTwoFactorChallenge,
  type SignInOutcome,
  type TwoFactorChallenge,
  type TwoFactorMethod,
  type TwoFactorPrompt,
} from '../model/twoFactor';
import { parseSignInResponse } from './parsers';

const message = 'Two-factor response was invalid.';

function asRecord(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== 'object' || Array.isArray(value)) {
    throw new Error(message);
  }

  return value as Record<string, unknown>;
}

function isMethod(value: unknown): value is TwoFactorMethod {
  return typeof value === 'string' && (twoFactorMethods as readonly string[]).includes(value);
}

function requireMethod(value: unknown): TwoFactorMethod {
  if (!isMethod(value)) {
    throw new Error(message);
  }

  return value;
}

function parsePrompt(value: unknown): TwoFactorPrompt {
  const record = asRecord(value);
  if (record.kind === 'enter_generated_code') {
    return { kind: 'enter_generated_code' };
  }

  if (record.kind === 'code_sent' && typeof record.destination === 'string') {
    return { destination: record.destination, kind: 'code_sent' };
  }

  throw new Error(message);
}

function parseDate(value: unknown): Date | null {
  const date = typeof value === 'string' ? new Date(value) : null;
  return date && !Number.isNaN(date.getTime()) ? date : null;
}

/** Methods this UI does not know yet are left out, so the page keeps working when the service adds one. */
export function parseTwoFactorChallenge(value: unknown): TwoFactorChallenge {
  const record = asRecord(value);
  if (!Array.isArray(record.methods)) {
    throw new Error(message);
  }

  return {
    activeMethod: requireMethod(record.activeMethod),
    defaultMethod: requireMethod(record.defaultMethod),
    methods: record.methods.filter(isMethod),
    prompt: parsePrompt(record.prompt),
    recoveryCodes: record.recoveryCodes === true,
    resendAvailableAt: parseDate(record.resendAvailableAt),
  };
}

export function parseOpenedTwoFactorChallenge(value: unknown): OpenedTwoFactorChallenge {
  return asRecord(value).redirectUrl === undefined
    ? { challenge: parseTwoFactorChallenge(value), kind: 'challenge' }
    : { kind: 'redirect', url: parseSignInResponse(value) };
}

export function parseSignInOutcome(value: unknown): SignInOutcome {
  return asRecord(value).twoFactorRequired === true
    ? { kind: 'two_factor' }
    : { kind: 'redirect', url: parseSignInResponse(value) };
}
