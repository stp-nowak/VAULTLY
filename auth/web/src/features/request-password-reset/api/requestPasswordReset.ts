import { fetchJson } from '@/shared/api';

export interface PasswordResetRequest {
  email: string;
  request?: string;
}

/** Asks for a reset link; the Identity API answers the same whether or not the email has an account. */
export async function requestPasswordReset(body: PasswordResetRequest): Promise<void> {
  await fetchJson<unknown>('/api/password-reset/requests', {
    body: JSON.stringify(body),
    headers: { 'Content-Type': 'application/json' },
    method: 'POST',
  });
}
