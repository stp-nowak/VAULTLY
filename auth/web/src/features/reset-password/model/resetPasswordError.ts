import { signInFailureOf, type SignInFailure } from '@/domain/authorization-request';

export type ResetPasswordErrorKey =
  | 'common:errors.tooManyAttempts'
  | 'errors.linkInvalid'
  | 'errors.methodDisabled'
  | 'errors.unknown'
  | 'errors.weakPassword';

const keys: Partial<Record<SignInFailure, ResetPasswordErrorKey>> = {
  rate_limited: 'common:errors.tooManyAttempts',
  reset_link_invalid: 'errors.linkInvalid',
  sign_in_method_disabled: 'errors.methodDisabled',
  weak_password: 'errors.weakPassword',
};

/** Translation key of the message for a refused new password; messages may use `{{min}}` and `{{max}}`. */
export function resetPasswordErrorKey(error: unknown): ResetPasswordErrorKey {
  return keys[signInFailureOf(error)] ?? 'errors.unknown';
}
