import { twoFactorSettingsErrorOf, type TwoFactorSettingsError } from '@/domain/identity';

type ErrorKey =
  | 'errors.alreadyOn'
  | 'errors.expired'
  | 'errors.invalidCode'
  | 'errors.methodUnavailable'
  | 'errors.resendTooSoon'
  | 'errors.tooManyAttempts'
  | 'errors.unknown';

const keys: Record<TwoFactorSettingsError, ErrorKey> = {
  expired: 'errors.expired',
  invalid_code: 'errors.invalidCode',
  invalid_input: 'errors.unknown',
  method_already_enabled: 'errors.alreadyOn',
  method_not_enabled: 'errors.methodUnavailable',
  resend_too_soon: 'errors.resendTooSoon',
  too_many_attempts: 'errors.tooManyAttempts',
};

/** Translation key (namespace `features/manage-two-factor`) of why a settings call failed. */
export function settingsErrorKey(error: unknown): ErrorKey {
  const refusal = twoFactorSettingsErrorOf(error);
  return refusal === null ? 'errors.unknown' : keys[refusal];
}
