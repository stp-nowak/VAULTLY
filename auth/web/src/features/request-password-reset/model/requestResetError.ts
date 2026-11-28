import { signInFailureOf, type SignInFailure } from '@/domain/authorization-request';

export type RequestResetErrorKey =
  'common:errors.tooManyAttempts' | 'errors.invalidEmail' | 'errors.methodDisabled' | 'errors.unknown';

const keys: Partial<Record<SignInFailure, RequestResetErrorKey>> = {
  invalid_input: 'errors.invalidEmail',
  rate_limited: 'common:errors.tooManyAttempts',
  sign_in_method_disabled: 'errors.methodDisabled',
};

/** Translation key of the message for a refused reset link request. */
export function requestResetErrorKey(error: unknown): RequestResetErrorKey {
  return keys[signInFailureOf(error)] ?? 'errors.unknown';
}
