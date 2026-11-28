import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';

import { renderRoute, server } from '@/shared/test';

import { ResetPasswordPage } from './ResetPasswordPage';

function renderResetPassword(url: string) {
  return renderRoute({ component: ResetPasswordPage, initialEntry: url, path: '/reset-password' });
}

async function choose(password: string) {
  await userEvent.type(await screen.findByLabelText('New password'), password);
  await userEvent.click(screen.getByRole('button', { name: 'Change password' }));
}

describe('ResetPasswordPage', () => {
  it('sets the new password with the token and points back to the sign-in', async () => {
    let sent: unknown;
    let csrf: string | null = null;
    server.use(
      http.post('*/api/password-reset', async ({ request }) => {
        sent = await request.json();
        csrf = request.headers.get('X-CSRF');
        return new HttpResponse(null, { status: 204 });
      }),
    );
    await renderResetPassword('/reset-password?token=abc&request=8f1c');

    await choose('correct horse battery staple');

    expect(await screen.findByRole('status')).toHaveTextContent('Your password was changed');
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/login?request=8f1c');
    expect(sent).toEqual({ password: 'correct horse battery staple', token: 'abc' });
    expect(csrf).toBe('1');
  });

  it('sends the user back to the app when the reset did not start from a sign-in', async () => {
    server.use(http.post('*/api/password-reset', () => new HttpResponse(null, { status: 204 })));
    await renderResetPassword('/reset-password?token=abc');

    await choose('correct horse battery staple');

    expect(await screen.findByText('Go back to the app and sign in.')).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument();
  });

  it.each([
    ['reset_link_invalid', 'This link is no longer valid. Ask for a new one from the sign-in page.'],
    ['weak_password', 'Use 12 to 128 characters for your password.'],
  ])('explains a refused reset (%s)', async (error, message) => {
    server.use(http.post('*/api/password-reset', () => HttpResponse.json({ error }, { status: 400 })));
    await renderResetPassword('/reset-password?token=abc');

    await choose('correct horse battery staple');

    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it('says the link is not valid when it has no token, without calling the API', async () => {
    const onRequest = vi.fn();
    server.events.on('request:start', onRequest);
    await renderResetPassword('/reset-password?request=8f1c');

    expect(screen.getByRole('alert')).toHaveTextContent('This password reset link is not valid. Ask for a new link.');
    expect(screen.getByRole('link', { name: 'Ask for a new link' })).toHaveAttribute(
      'href',
      '/forgot-password?request=8f1c',
    );
    expect(onRequest).not.toHaveBeenCalled();
    server.events.removeListener('request:start', onRequest);
  });
});
