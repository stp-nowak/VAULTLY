import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { navigateToUrl } from '@/shared/lib';
import { renderRoute, server } from '@/shared/test';

import { CompleteRegistrationPage } from './CompleteRegistrationPage';

vi.mock('@/shared/lib', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@/shared/lib')>()),
  navigateToUrl: vi.fn(),
}));

function linkWorks() {
  server.use(http.post('*/api/registrations/lookup', () => HttpResponse.json({ email: 'ada@example.com' })));
}

function completionAnswers(response: () => Response) {
  server.use(http.post('*/api/registrations/completion', response));
}

async function fillIn() {
  await userEvent.type(await screen.findByLabelText('Name'), 'Ada Lovelace');
  await userEvent.type(screen.getByLabelText('Password'), 'correct horse battery staple');
  await userEvent.click(screen.getByRole('button', { name: 'Create account' }));
}

function renderPage(search = '?token=link-token') {
  return renderRoute({
    component: CompleteRegistrationPage,
    initialEntry: `/complete-registration${search}`,
    path: '/complete-registration',
  });
}

describe('CompleteRegistrationPage', () => {
  beforeEach(() => {
    vi.mocked(navigateToUrl).mockClear();
  });

  it('creates the account for the link and leaves for the app', async () => {
    let sent: unknown;
    linkWorks();
    server.use(
      http.post('*/api/registrations/completion', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json({ redirectUrl: 'https://app.test/api/auth/callback?code=c&state=s' });
      }),
    );
    await renderPage();

    expect(await screen.findByRole('heading', { name: 'Finish creating your account' })).toBeInTheDocument();
    expect(await screen.findByLabelText('Email')).toHaveValue('ada@example.com');

    await fillIn();

    await vi.waitFor(() =>
      expect(navigateToUrl).toHaveBeenCalledWith('https://app.test/api/auth/callback?code=c&state=s'),
    );
    expect(sent).toEqual({ name: 'Ada Lovelace', password: 'correct horse battery staple', token: 'link-token' });
  });

  it('says to sign in from the app when the sign-in it started from is over', async () => {
    linkWorks();
    completionAnswers(() => HttpResponse.json({ redirectUrl: null }));
    await renderPage();

    await fillIn();

    expect(await screen.findByText('Your account is ready. Go back to the app and sign in.')).toBeInTheDocument();
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
    expect(navigateToUrl).not.toHaveBeenCalled();
  });

  it('explains a password the server refuses', async () => {
    linkWorks();
    completionAnswers(() => HttpResponse.json({ error: 'weak_password' }, { status: 400 }));
    await renderPage();

    await fillIn();

    expect(await screen.findByRole('alert')).toHaveTextContent('Use 12 to 128 characters for your password.');
  });

  it('says the link no longer works when the server does not know it', async () => {
    server.use(
      http.post('*/api/registrations/lookup', () =>
        HttpResponse.json({ error: 'registration_link_invalid' }, { status: 400 }),
      ),
    );
    await renderPage();

    expect(await screen.findByRole('alert')).toHaveTextContent('This link is no longer valid.');
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
  });

  it('says the link no longer works without asking when it has no token', async () => {
    const lookup = vi.fn(() => HttpResponse.json({ email: 'ada@example.com' }));
    server.use(http.post('*/api/registrations/lookup', lookup));
    await renderPage('');

    expect(await screen.findByRole('alert')).toHaveTextContent('This link is no longer valid.');
    expect(lookup).not.toHaveBeenCalled();
  });
});
