import {
  twoFactorMethods,
  type TwoFactorConfirmation,
  type TwoFactorMethod,
  type TwoFactorPrompt,
  type TwoFactorSetup,
  type TwoFactorStatus,
} from '../model/twoFactor';

type JsonRecord = Record<string, unknown>;

function asRecord(value: unknown, what: string): JsonRecord {
  if (!value || typeof value !== 'object' || Array.isArray(value)) {
    throw new Error(`${what} was invalid.`);
  }

  return value as JsonRecord;
}

function isMethod(value: unknown): value is TwoFactorMethod {
  return typeof value === 'string' && (twoFactorMethods as readonly string[]).includes(value);
}

/** Methods this app knows; unknown ones (a method added to the service later) are left out. */
function knownMethods(value: unknown): TwoFactorMethod[] {
  return Array.isArray(value) ? value.filter(isMethod) : [];
}

function stringOf(record: JsonRecord, key: string, what: string): string {
  const value = record[key];
  if (typeof value !== 'string' || !value) {
    throw new Error(`${what} was invalid.`);
  }

  return value;
}

function dateOrNull(value: unknown): Date | null {
  return typeof value === 'string' ? new Date(value) : null;
}

export function parseTwoFactorPrompt(value: unknown): TwoFactorPrompt {
  const record = asRecord(value, 'Two-step verification prompt');
  const what = 'Two-step verification prompt';
  switch (record.kind) {
    case 'code_sent':
      return { destination: stringOf(record, 'destination', what), kind: 'code_sent' };
    case 'enter_generated_code':
      return { kind: 'enter_generated_code' };
    case 'scan_qr_code':
      return { key: stringOf(record, 'key', what), keyUri: stringOf(record, 'keyUri', what), kind: 'scan_qr_code' };
    default:
      throw new Error(`${what} was invalid.`);
  }
}

export function parseTwoFactorStatus(value: unknown): TwoFactorStatus {
  const record = asRecord(value, 'Two-step verification status');
  return {
    availableMethods: knownMethods(record.availableMethods),
    defaultMethod: isMethod(record.defaultMethod) ? record.defaultMethod : null,
    enabledMethods: knownMethods(record.enabledMethods),
    recoveryCodesLeft: typeof record.recoveryCodesLeft === 'number' ? record.recoveryCodesLeft : 0,
    recoveryCodesMethod: isMethod(record.recoveryCodesMethod) ? record.recoveryCodesMethod : null,
  };
}

export function parseTwoFactorSetup(value: unknown): TwoFactorSetup {
  const record = asRecord(value, 'Two-step verification setup');
  return { prompt: parseTwoFactorPrompt(record.prompt), resendAvailableAt: dateOrNull(record.resendAvailableAt) };
}

export function parseTwoFactorConfirmation(value: unknown): TwoFactorConfirmation {
  const record = asRecord(value, 'Two-step verification confirmation');
  if (!isMethod(record.activeMethod)) {
    throw new Error('Two-step verification confirmation was invalid.');
  }

  return {
    activeMethod: record.activeMethod,
    methods: knownMethods(record.methods),
    prompt: parseTwoFactorPrompt(record.prompt),
    recoveryCodes: record.recoveryCodes === true,
    resendAvailableAt: dateOrNull(record.resendAvailableAt),
  };
}

/** Recovery codes handed out once: after turning on a method that gives them, or on request. */
export function parseRecoveryCodes(value: unknown, key: 'codes' | 'recoveryCodes'): string[] {
  const codes = value && typeof value === 'object' ? (value as JsonRecord)[key] : undefined;
  return Array.isArray(codes) ? codes.filter((code): code is string => typeof code === 'string') : [];
}
