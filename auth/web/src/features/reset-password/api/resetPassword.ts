import { fetchJson } from '@/shared/api';

export interface NewPassword {
  password: string;
  token: string;
}

/** Sets a new password with the token of an emailed reset link. */
export async function resetPassword(body: NewPassword): Promise<void> {
  await fetchJson<unknown>('/api/password-reset', {
    body: JSON.stringify(body),
    headers: { 'Content-Type': 'application/json' },
    method: 'POST',
  });
}
