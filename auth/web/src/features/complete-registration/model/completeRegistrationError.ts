import { signInFailureOf, type SignInFailure } from '@/domain/authorization-request';

export type CompleteRegistrationErrorKey =
  | 'common:errors.tooManyAttempts'
  | 'errors.invalidName'
  | 'errors.linkInvalid'
  | 'errors.methodDisabled'
  | 'errors.unknown'
  | 'errors.weakPassword';

const keys: Partial<Record<SignInFailure, CompleteRegistrationErrorKey>> = {
  invalid_input: 'errors.invalidName',
  rate_limited: 'common:errors.tooManyAttempts',
  registration_link_invalid: 'errors.linkInvalid',
  sign_in_method_disabled: 'errors.methodDisabled',
  weak_password: 'errors.weakPassword',
};

/** Translation key of the message for a refused registration; messages may use `{{min}}` and `{{max}}`. */
export function completeRegistrationErrorKey(error: unknown): CompleteRegistrationErrorKey {
  return keys[signInFailureOf(error)] ?? 'errors.unknown';
}
