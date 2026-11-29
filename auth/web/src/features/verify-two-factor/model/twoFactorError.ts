import { signInFailureOf, type SignInFailure } from '@/domain/authorization-request';

export type TwoFactorErrorKey =
  | 'common:errors.tooManyAttempts'
  | 'domain/authorization-request:invalidLink'
  | 'errors.expired'
  | 'errors.invalidCode'
  | 'errors.methodUnavailable'
  | 'errors.resendTooSoon'
  | 'errors.unknown';

const keys: Partial<Record<SignInFailure, TwoFactorErrorKey>> = {
  challenge_expired: 'errors.expired',
  invalid_code: 'errors.invalidCode',
  rate_limited: 'common:errors.tooManyAttempts',
  request_expired: 'domain/authorization-request:invalidLink',
  resend_too_soon: 'errors.resendTooSoon',
  two_factor_method_not_enabled: 'errors.methodUnavailable',
};

/** Translation key of the message for a refused two-factor code, method switch or resend. */
export function twoFactorErrorKey(error: unknown): TwoFactorErrorKey {
  return keys[signInFailureOf(error)] ?? 'errors.unknown';
}
