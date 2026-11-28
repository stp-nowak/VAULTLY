import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';

import { renderRoute, server } from '@/shared/test';

import { ForgotPasswordPage } from './ForgotPasswordPage';

const sentMessage =
  "If an account with that email exists, we've sent it a link to reset the password. Check your inbox.";

function renderForgotPassword(url = '/forgot-password?request=8f1c') {
  return renderRoute({ component: ForgotPasswordPage, initialEntry: url, path: '/forgot-password' });
}

async function requestLinkFor(email: string) {
  await userEvent.type(await screen.findByLabelText('Email'), email);
  await userEvent.click(screen.getByRole('button', { name: 'Send reset link' }));
}

describe('ForgotPasswordPage', () => {
  it('asks for a link with the sign-in to return to and says the same for every email', async () => {
    let sent: unknown;
    let csrf: string | null = null;
    server.use(
      http.post('*/api/password-reset/requests', async ({ request }) => {
        sent = await request.json();
        csrf = request.headers.get('X-CSRF');
        return new HttpResponse(null, { status: 202 });
      }),
    );
    await renderForgotPassword();

    expect(screen.getByRole('heading', { name: 'Forgot your password?' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Back to sign in' })).toHaveAttribute('href', '/login?request=8f1c');

    await requestLinkFor('ada@example.com');

    expect(await screen.findByRole('status')).toHaveTextContent(sentMessage);
    expect(screen.queryByRole('form', { name: 'Reset your password' })).not.toBeInTheDocument();
    expect(sent).toEqual({ email: 'ada@example.com', request: '8f1c' });
    expect(csrf).toBe('1');
  });

  it('works without a sign-in to return to', async () => {
    let sent: unknown;
    server.use(
      http.post('*/api/password-reset/requests', async ({ request }) => {
        sent = await request.json();
        return new HttpResponse(null, { status: 202 });
      }),
    );
    await renderForgotPassword('/forgot-password');

    expect(screen.queryByRole('link', { name: 'Back to sign in' })).not.toBeInTheDocument();

    await requestLinkFor('nobody@example.com');

    expect(await screen.findByRole('status')).toHaveTextContent(sentMessage);
    expect(sent).toEqual({ email: 'nobody@example.com' });
  });

  it('says when there were too many attempts', async () => {
    server.use(http.post('*/api/password-reset/requests', () => new HttpResponse(null, { status: 429 })));
    await renderForgotPassword();

    await requestLinkFor('ada@example.com');

    expect(await screen.findByRole('alert')).toHaveTextContent('Too many attempts. Wait a minute and try again.');
  });
});
