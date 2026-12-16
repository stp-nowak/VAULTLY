import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';

import { server } from '@/shared/test';

import { lookUpRegistration } from './registrationApi';

describe('registration api', () => {
  it('sends the token in the body and reads the email', async () => {
    let sent: unknown;
    server.use(
      http.post('*/api/registrations/lookup', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json({ email: 'ada@example.com' });
      }),
    );

    await expect(lookUpRegistration('link-token')).resolves.toEqual({ email: 'ada@example.com' });
    expect(sent).toEqual({ token: 'link-token' });
  });

  it('returns null for a link that is no longer valid', async () => {
    server.use(
      http.post('*/api/registrations/lookup', () =>
        HttpResponse.json({ error: 'registration_link_invalid' }, { status: 400 }),
      ),
    );

    await expect(lookUpRegistration('old')).resolves.toBeNull();
  });

  it('throws other failures', async () => {
    server.use(http.post('*/api/registrations/lookup', () => new HttpResponse(null, { status: 500 })));

    await expect(lookUpRegistration('link-token')).rejects.toThrow();
  });
});
