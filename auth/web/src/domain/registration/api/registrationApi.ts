import { fetchJson, HttpError } from '@/shared/api';

import type { Registration } from '../model/types';

/** Registration endpoints of the Identity API (auth/src), same origin. The link's token only travels in POST bodies. */
export const registrationRoutes = {
  completion: '/api/registrations/completion',
  lookup: '/api/registrations/lookup',
} as const;

function isLinkInvalid(error: unknown): boolean {
  return (
    error instanceof HttpError &&
    error.status === 400 &&
    (error.payload as Record<string, unknown> | null)?.error === 'registration_link_invalid'
  );
}

function parseRegistration(value: unknown): Registration {
  const email = value && typeof value === 'object' ? (value as Record<string, unknown>).email : undefined;
  if (typeof email !== 'string' || !email) {
    throw new Error('Registration response was invalid.');
  }

  return { email };
}

/** The registration of an emailed link; `null` when the link is no longer valid. Other failures throw. */
export async function lookUpRegistration(token: string): Promise<Registration | null> {
  try {
    return parseRegistration(
      await fetchJson<unknown>(registrationRoutes.lookup, {
        body: JSON.stringify({ token }),
        headers: { 'Content-Type': 'application/json' },
        method: 'POST',
      }),
    );
  } catch (error) {
    if (isLinkInvalid(error)) {
      return null;
    }

    throw error;
  }
}
