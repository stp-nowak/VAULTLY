import { authorizationRequestRoutes } from '@/domain/authorization-request';
import { fetchJson } from '@/shared/api';

export interface RegistrationStart {
  /** Token of the solved CAPTCHA; works once. */
  captchaToken: string;
  email: string;
}

/** Emails a link that finishes creating an account; the answer is the same whether or not the email has one. */
export async function startRegistration(requestId: string, start: RegistrationStart): Promise<void> {
  await fetchJson<unknown>(authorizationRequestRoutes.registration(requestId), {
    body: JSON.stringify(start),
    headers: { 'Content-Type': 'application/json' },
    method: 'POST',
  });
}
