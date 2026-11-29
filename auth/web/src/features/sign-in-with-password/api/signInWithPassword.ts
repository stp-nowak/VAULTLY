import { authorizationRequestRoutes, parseSignInOutcome, type SignInOutcome } from '@/domain/authorization-request';
import { fetchJson } from '@/shared/api';

export interface PasswordCredentials {
  email: string;
  password: string;
}

/** Signs in for an authorization request: on to the app, or first to the two-factor step. */
export async function signInWithPassword(requestId: string, credentials: PasswordCredentials): Promise<SignInOutcome> {
  return parseSignInOutcome(
    await fetchJson<unknown>(authorizationRequestRoutes.passwordSignIn(requestId), {
      body: JSON.stringify(credentials),
      headers: { 'Content-Type': 'application/json' },
      method: 'POST',
    }),
  );
}
