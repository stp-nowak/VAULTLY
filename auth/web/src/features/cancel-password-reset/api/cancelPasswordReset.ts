import { fetchJson } from '@/shared/api';

/** Invalidates a reset link; the Identity API answers the same for links that are already unusable. */
export async function cancelPasswordReset(token: string): Promise<void> {
  await fetchJson<unknown>('/api/password-reset/cancellation', {
    body: JSON.stringify({ token }),
    headers: { 'Content-Type': 'application/json' },
    method: 'POST',
  });
}
