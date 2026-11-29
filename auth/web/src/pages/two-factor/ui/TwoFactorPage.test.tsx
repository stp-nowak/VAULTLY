import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { navigateToUrl } from '@/shared/lib';
import { renderRoute, server } from '@/shared/test';

import { TwoFactorPage } from './TwoFactorPage';

vi.mock('@/shared/lib', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/shared/lib')>()),
  navigateToUrl: vi.fn(),
}));

const callback = 'https://app.test/api/auth/callback?code=c&state=s';

const appChallenge = {
  activeMethod: 'authenticator',
  defaultMethod: 'authenticator',
  methods: ['authenticator', 'email'],
  prompt: { kind: 'enter_generated_code' },
  recoveryCodes: true,
  resendAvailableAt: null,
};

const emailChallenge = {
  ...appChallenge,
  activeMethod: 'email',
  prompt: { destination: 'a***@example.com', kind: 'code_sent' },
  resendAvailableAt: new Date(Date.now() + 42_000).toISOString(),
};

function opensWith(body: Record<string, unknown>, status = 200) {
  server.use(http.post('*/api/authorization-requests/:id/two-factor', () => HttpResponse.json(body, { status })));
}

function renderTwoFactor(url = '/two-factor?request=8f1c') {
  return renderRoute({ component: TwoFactorPage, initialEntry: url, path: '/two-factor' });
}

async function enterCode(code: string) {
  await userEvent.type(await screen.findByLabelText('Code'), code);
  await userEvent.click(screen.getByRole('button', { name: 'Verify' }));
}

describe('TwoFactorPage', () => {
  beforeEach(() => {
    vi.mocked(navigateToUrl).mockClear();
  });

  it('asks for the code of the default method and leaves for the app once it is right', async () => {
    let sent: unknown;
    opensWith(appChallenge);
    server.use(
      http.post('*/api/authorization-requests/:id/two-factor/verify', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json({ redirectUrl: callback });
      }),
    );
    await renderTwoFactor();

    expect(await screen.findByText('Enter the 6-digit code from your authenticator app.')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('switch', { name: 'Trust this device for 30 days' }));
    await enterCode('246810');

    await vi.waitFor(() => expect(navigateToUrl).toHaveBeenCalledWith(callback));
    expect(sent).toEqual({ code: '246810', trustDevice: true });
  });

  it('says where an emailed code went and when another can be sent', async () => {
    opensWith(emailChallenge);
    await renderTwoFactor();

    expect(await screen.findByText('We sent a code to a***@example.com.')).toBeInTheDocument();
    expect(screen.getByText(/^Resend code in 0:4\d$/)).toBeInTheDocument();
  });

  it('sends a new code once the wait is over', async () => {
    let resent = false;
    opensWith({ ...emailChallenge, resendAvailableAt: new Date(Date.now() - 1000).toISOString() });
    server.use(
      http.post('*/api/authorization-requests/:id/two-factor/methods/email/resend', () => {
        resent = true;
        return HttpResponse.json(emailChallenge);
      }),
    );
    await renderTwoFactor();

    await userEvent.click(await screen.findByRole('button', { name: 'Resend code' }));

    expect(await screen.findByText(/^Resend code in 0:4\d$/)).toBeInTheDocument();
    expect(resent).toBe(true);
  });

  it('explains a wrong code and lets the user try again', async () => {
    opensWith(appChallenge);
    server.use(
      http.post('*/api/authorization-requests/:id/two-factor/verify', () =>
        HttpResponse.json({ error: 'invalid_code' }, { status: 400 }),
      ),
    );
    await renderTwoFactor();

    await enterCode('000000');

    expect(await screen.findByRole('alert')).toHaveTextContent("That code didn't work. Try again.");
    expect(screen.getByRole('button', { name: 'Verify' })).toBeEnabled();
    expect(navigateToUrl).not.toHaveBeenCalled();
  });

  it('switches to another method of the user', async () => {
    opensWith(appChallenge);
    server.use(
      http.post('*/api/authorization-requests/:id/two-factor/methods/email', () => HttpResponse.json(emailChallenge)),
    );
    await renderTwoFactor();

    await userEvent.click(await screen.findByRole('button', { name: 'Use a different method' }));
    expect(screen.getByRole('heading', { name: 'Choose how to verify' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Authenticator app/ })).not.toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: /Email code/ }));

    expect(await screen.findByText('We sent a code to a***@example.com.')).toBeInTheDocument();
  });

  it('signs in with a recovery code', async () => {
    let sent: unknown;
    opensWith(appChallenge);
    server.use(
      http.post('*/api/authorization-requests/:id/two-factor/recovery-code', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json({ redirectUrl: callback });
      }),
    );
    await renderTwoFactor();

    await userEvent.click(await screen.findByRole('button', { name: 'Use a different method' }));
    await userEvent.click(screen.getByRole('button', { name: /Recovery code/ }));
    expect(screen.getByText('Enter one of your recovery codes.')).toBeInTheDocument();
    await enterCode('ABCDE-23456');

    await vi.waitFor(() => expect(navigateToUrl).toHaveBeenCalledWith(callback));
    expect(sent).toEqual({ code: 'ABCDE-23456', trustDevice: false });
  });

  it('offers no other method when the user has only one and no recovery codes', async () => {
    opensWith({ ...emailChallenge, methods: ['email'], recoveryCodes: false });
    await renderTwoFactor();

    expect(await screen.findByText('We sent a code to a***@example.com.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Use a different method' })).not.toBeInTheDocument();
  });

  it('leaves for the app right away on a trusted browser', async () => {
    opensWith({ redirectUrl: callback });
    await renderTwoFactor();

    await vi.waitFor(() => expect(navigateToUrl).toHaveBeenCalledWith(callback));
    expect(screen.getByRole('status')).toHaveTextContent('Signing you in…');
  });

  it('sends the user back to sign in when the step expired', async () => {
    opensWith({ error: 'challenge_expired' }, 400);
    await renderTwoFactor();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'This sign-in expired or had too many wrong codes. Sign in again.',
    );
    expect(screen.getByRole('link', { name: '← Back to sign in' })).toHaveAttribute('href', '/login?request=8f1c');
  });

  it('treats a missing request as an invalid link without calling the service', async () => {
    const onRequest = vi.fn();
    server.events.on('request:start', onRequest);
    await renderTwoFactor('/two-factor');

    expect(screen.getByRole('alert')).toHaveTextContent('This sign-in link is no longer valid.');
    expect(onRequest).not.toHaveBeenCalled();
    server.events.removeAllListeners();
  });
});
