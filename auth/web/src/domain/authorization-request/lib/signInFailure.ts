import { HttpError } from '@/shared/api';

/** Why a password sign-in, two-factor step, registration or reset was refused, as the Identity API reports it. */
export type SignInFailure =
  | 'captcha_failed'
  | 'challenge_expired'
  | 'invalid_code'
  | 'invalid_credentials'
  | 'invalid_input'
  | 'rate_limited'
  | 'registration_link_invalid'
  | 'request_expired'
  | 'resend_too_soon'
  | 'reset_link_invalid'
  | 'sign_in_method_disabled'
  | 'two_factor_method_not_enabled'
  | 'unknown'
  | 'weak_password';

const knownFailures: readonly SignInFailure[] = [
  'captcha_failed',
  'challenge_expired',
  'invalid_code',
  'invalid_credentials',
  'invalid_input',
  'registration_link_invalid',
  'request_expired',
  'resend_too_soon',
  'reset_link_invalid',
  'sign_in_method_disabled',
  'two_factor_method_not_enabled',
  'weak_password',
];

function isKnownFailure(value: unknown): value is SignInFailure {
  return typeof value === 'string' && (knownFailures as readonly string[]).includes(value);
}

/** Reads the failure code of a rejected password sign-in, registration or reset; anything unexpected is `unknown`. */
export function signInFailureOf(error: unknown): SignInFailure {
  if (!(error instanceof HttpError)) {
    return 'unknown';
  }

  if (error.status === 429) {
    return 'rate_limited';
  }

  const code =
    error.payload && typeof error.payload === 'object' ? (error.payload as Record<string, unknown>).error : undefined;
  return isKnownFailure(code) ? code : 'unknown';
}
