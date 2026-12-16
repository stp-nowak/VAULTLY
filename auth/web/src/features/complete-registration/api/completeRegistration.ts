import { registrationRoutes } from '@/domain/registration';
import { fetchJson } from '@/shared/api';

export interface RegistrationDetails {
  name: string;
  password: string;
  token: string;
}

function parseRedirectUrl(value: unknown): string | null {
  const redirectUrl = value && typeof value === 'object' ? (value as Record<string, unknown>).redirectUrl : undefined;
  if (redirectUrl === null) {
    return null;
  }

  if (typeof redirectUrl !== 'string' || !/^https?:\/\//.test(redirectUrl)) {
    throw new Error('Registration response was invalid.');
  }

  return redirectUrl;
}

/**
 * Creates the account of an emailed link. Resolves to where the browser goes next, or `null` when the sign-in it
 * started from is over and the user signs in from the app again.
 */
export async function completeRegistration(details: RegistrationDetails): Promise<string | null> {
  return parseRedirectUrl(
    await fetchJson<unknown>(registrationRoutes.completion, {
      body: JSON.stringify(details),
      headers: { 'Content-Type': 'application/json' },
      method: 'POST',
    }),
  );
}
