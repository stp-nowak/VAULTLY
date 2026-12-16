import { signInFailureOf, type SignInFailure } from '@/domain/authorization-request';

export type StartRegistrationErrorKey =
  | 'common:errors.tooManyAttempts'
  | 'domain/authorization-request:invalidLink'
  | 'errors.captchaFailed'
  | 'errors.invalidEmail'
  | 'errors.methodDisabled'
  | 'errors.unknown';

const keys: Partial<Record<SignInFailure, StartRegistrationErrorKey>> = {
  captcha_failed: 'errors.captchaFailed',
  invalid_input: 'errors.invalidEmail',
  rate_limited: 'common:errors.tooManyAttempts',
  request_expired: 'domain/authorization-request:invalidLink',
  sign_in_method_disabled: 'errors.methodDisabled',
};

/** Translation key of the message for a registration link that could not be sent. */
export function startRegistrationErrorKey(error: unknown): StartRegistrationErrorKey {
  return keys[signInFailureOf(error)] ?? 'errors.unknown';
}
