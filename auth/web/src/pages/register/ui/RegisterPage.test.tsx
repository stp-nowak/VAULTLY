import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { navigateToUrl } from '@/shared/lib';
import { renderRoute, server } from '@/shared/test';

import { RegisterPage } from './RegisterPage';

vi.mock('@/shared/lib', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/shared/lib')>()),
  navigateToUrl: vi.fn(),
}));

const turnstile = {
  remove: vi.fn(),
  render: vi.fn((_container: HTMLElement, options: { callback: (token: string) => void; sitekey: string }) => {
    options.callback(`token-${turnstile.render.mock.calls.length}`);
    return 'widget-1';
  }),
  reset: vi.fn(),
};

function respondWith(overrides: Record<string, unknown> = {}) {
  server.use(
    http.get('*/api/authorization-requests/:id', () =>
      HttpResponse.json({
        captchaSiteKey: 'site-key',
        clientName: 'Vaultly',
        id: '8f1c',
        passwordSignIn: true,
        providers: [],
        status: 'pending',
        ...overrides,
      }),
    ),
  );
}

async function fillIn() {
  await userEvent.type(await screen.findByLabelText('Email'), 'ada@example.com');
  await userEvent.click(screen.getByRole('button', { name: 'Continue' }));
}

function renderRegister() {
  return renderRoute({ component: RegisterPage, initialEntry: '/register?request=8f1c', path: '/register' });
}

describe('RegisterPage', () => {
  beforeEach(() => {
    vi.mocked(navigateToUrl).mockClear();
    vi.clearAllMocks();
    vi.stubGlobal('turnstile', turnstile);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('emails the link and says to check the inbox', async () => {
    let sent: unknown;
    respondWith();
    server.use(
      http.post('*/api/authorization-requests/:id/registration', async ({ request }) => {
        sent = await request.json();
        return new HttpResponse(null, { status: 202 });
      }),
    );
    await renderRegister();

    expect(await screen.findByRole('heading', { name: 'Create your Vaultly account' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/login?request=8f1c');

    await fillIn();

    expect(await screen.findByText(/We've sent a link to ada@example.com/)).toBeInTheDocument();
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
    expect(navigateToUrl).not.toHaveBeenCalled();
    expect(sent).toEqual({ captchaToken: 'token-1', email: 'ada@example.com' });
    expect(turnstile.render).toHaveBeenCalledWith(
      expect.any(HTMLElement),
      expect.objectContaining({ sitekey: 'site-key' }),
    );
  });

  it('asks for a new check when the server refuses the CAPTCHA', async () => {
    respondWith();
    server.use(
      http.post('*/api/authorization-requests/:id/registration', () =>
        HttpResponse.json({ error: 'captcha_failed' }, { status: 400 }),
      ),
    );
    await renderRegister();

    await fillIn();

    expect(await screen.findByRole('alert')).toHaveTextContent("We couldn't confirm you're human. Please try again.");
    expect(turnstile.reset).toHaveBeenCalledWith('widget-1');
    expect(screen.getByRole('button', { name: 'Continue' })).toBeDisabled();
  });

  it('keeps the button disabled until the check is solved', async () => {
    turnstile.render.mockImplementationOnce(() => 'widget-1');
    respondWith();
    await renderRegister();

    expect(await screen.findByRole('button', { name: 'Continue' })).toBeDisabled();
  });

  it('says the sign-in is over when it expired meanwhile', async () => {
    respondWith();
    server.use(
      http.post('*/api/authorization-requests/:id/registration', () =>
        HttpResponse.json({ error: 'request_expired' }, { status: 400 }),
      ),
    );
    await renderRegister();

    await fillIn();

    expect(await screen.findByRole('alert')).toHaveTextContent('This sign-in link is no longer valid');
  });

  it('says registering is unavailable when password sign-in is switched off', async () => {
    respondWith({
      passwordSignIn: false,
      providers: [{ id: 'google', name: 'Google', startUrl: '/google/authorize?request=8f1c' }],
    });
    await renderRegister();

    expect(await screen.findByRole('alert')).toHaveTextContent('Creating an account with a password is not available.');
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
  });
});
