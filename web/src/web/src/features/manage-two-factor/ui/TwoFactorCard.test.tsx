import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import type { TwoFactorMethod } from '@/domain/identity';
import { server } from '@/shared/test/msw/server';
import { pickOption } from '@/shared/test/pickOption';
import { renderWithProviders } from '@/shared/test/renderWithProviders';

import { TwoFactorCard } from './TwoFactorCard';

const goodCode = '123456';
const setupKey = 'JBSWY3DPEHPK3PXP';
const newCodes = Array.from({ length: 10 }, (_, index) => `CODE${index}-XXXXX`);

interface Account {
  defaultMethod: TwoFactorMethod | null;
  enabled: TwoFactorMethod[];
  recoveryCodesLeft: number;
}

interface SentChange {
  body: unknown;
  path: string;
}

/** The web API's two-step verification settings for one account; records the changes the card sends. */
function fakeTwoFactorApi(account: Account): SentChange[] {
  const sent: SentChange[] = [];
  const confirmation = (activeMethod: TwoFactorMethod) => ({
    activeMethod,
    methods: account.enabled,
    prompt:
      activeMethod === 'email'
        ? { destination: 'a***@example.com', kind: 'code_sent' }
        : { kind: 'enter_generated_code' },
    recoveryCodes: account.recoveryCodesLeft > 0,
    resendAvailableAt: activeMethod === 'email' ? new Date(Date.now() + 60_000).toISOString() : null,
  });
  const record = async (request: Request) => {
    const body: unknown = await request.json();
    sent.push({ body, path: new URL(request.url).pathname });
    return body as { code?: string; isRecoveryCode?: boolean; method?: TwoFactorMethod };
  };
  const refused = (error: string) => HttpResponse.json({ error }, { status: 400 });

  server.use(
    http.get('*/api/auth/two-factor', () =>
      HttpResponse.json({
        availableMethods: ['authenticator', 'email'],
        defaultMethod: account.defaultMethod,
        enabledMethods: account.enabled,
        recoveryCodesLeft: account.recoveryCodesLeft,
        recoveryCodesMethod: account.enabled.includes('authenticator') ? 'authenticator' : null,
      }),
    ),
    http.post('*/api/auth/two-factor/methods/:method/setup', ({ params }) =>
      HttpResponse.json(
        params.method === 'authenticator'
          ? {
              prompt: {
                destination: null,
                key: setupKey,
                keyUri: `otpauth://totp/Vaultly?secret=${setupKey}`,
                kind: 'scan_qr_code',
              },
              resendAvailableAt: null,
            }
          : {
              prompt: { destination: 'a***@example.com', key: null, keyUri: null, kind: 'code_sent' },
              resendAvailableAt: new Date(Date.now() + 60_000).toISOString(),
            },
      ),
    ),
    http.post('*/api/auth/two-factor/methods/:method/confirm', async ({ params, request }) => {
      const method = params.method as TwoFactorMethod;
      if ((await record(request)).code !== goodCode) {
        return refused('invalid_code');
      }

      account.enabled = [...account.enabled, method];
      account.defaultMethod ??= method;
      const gives = method === 'authenticator' && account.recoveryCodesLeft === 0;
      account.recoveryCodesLeft = gives ? newCodes.length : account.recoveryCodesLeft;
      return HttpResponse.json({ recoveryCodes: gives ? newCodes : null });
    }),
    http.put('*/api/auth/two-factor/default', async ({ request }) => {
      account.defaultMethod = (await record(request)).method ?? null;
      return new HttpResponse(null, { status: 204 });
    }),
    http.post('*/api/auth/two-factor/confirmation', () => HttpResponse.json(confirmation(account.defaultMethod!))),
    http.post('*/api/auth/two-factor/confirmation/methods/:method', ({ params }) =>
      HttpResponse.json(confirmation(params.method as TwoFactorMethod)),
    ),
    http.post('*/api/auth/two-factor/methods/:method/disable', async ({ params, request }) => {
      const body = await record(request);
      if (!body.isRecoveryCode && body.code !== goodCode) {
        return refused('invalid_code');
      }

      account.enabled = account.enabled.filter((method) => method !== params.method);
      account.defaultMethod = account.enabled[0] ?? null;
      account.recoveryCodesLeft = account.enabled.includes('authenticator') ? account.recoveryCodesLeft : 0;
      return new HttpResponse(null, { status: 204 });
    }),
    http.post('*/api/auth/two-factor/recovery-codes', async ({ request }) => {
      await record(request);
      return HttpResponse.json({ codes: newCodes });
    }),
  );

  return sent;
}

function methodRow(label: string): HTMLElement {
  return screen.getByText(label, { selector: 'li p' }).closest('li')!;
}

describe('TwoFactorCard', () => {
  beforeEach(() => {
    URL.createObjectURL = vi.fn(() => 'blob:recovery-codes');
    URL.revokeObjectURL = vi.fn();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('shows every method with whether it is on, the default and the codes left', async () => {
    fakeTwoFactorApi({ defaultMethod: 'authenticator', enabled: ['authenticator'], recoveryCodesLeft: 8 });

    renderWithProviders(<TwoFactorCard />);

    expect(await screen.findByRole('button', { name: 'Turn off Authenticator app' })).toBeInTheDocument();
    expect(within(methodRow('Authenticator app')).getByText('Default')).toBeInTheDocument();
    expect(within(methodRow('Authenticator app')).getByText('On')).toBeInTheDocument();
    expect(within(methodRow('Email code')).getByText('Off')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Turn on Email code' })).toBeInTheDocument();
    expect(within(methodRow('Authenticator app')).getByText('8 codes left')).toBeInTheDocument();
    expect(screen.queryByText('Default method')).not.toBeInTheDocument();
  });

  it('turns the authenticator app on and shows the recovery codes once, with copy and download', async () => {
    const user = userEvent.setup();
    fakeTwoFactorApi({ defaultMethod: null, enabled: [], recoveryCodesLeft: 0 });
    const clicked = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    renderWithProviders(<TwoFactorCard />);

    await user.click(await screen.findByRole('button', { name: 'Turn on Authenticator app' }));
    const setup = await screen.findByRole('dialog', { name: 'Turn on Authenticator app' });
    expect(await within(setup).findByRole('img', { name: /QR code/ })).toBeInTheDocument();
    expect(within(setup).getByText('JBSW Y3DP EHPK 3PXP')).toBeInTheDocument();

    await user.type(within(setup).getByLabelText('Code'), '000000');
    await user.click(within(setup).getByRole('button', { name: 'Turn on' }));
    expect(await within(setup).findByText("That code didn't work. Try again.")).toBeInTheDocument();

    await user.clear(within(setup).getByLabelText('Code'));
    await user.type(within(setup).getByLabelText('Code'), goodCode);
    await user.click(within(setup).getByRole('button', { name: 'Turn on' }));

    const codes = await screen.findByRole('dialog', { name: 'Save your recovery codes' });
    expect(
      within(within(codes).getByRole('list', { name: 'Your recovery codes' })).getAllByRole('listitem'),
    ).toHaveLength(10);

    await user.click(within(codes).getByRole('button', { name: 'Copy' }));
    expect(await navigator.clipboard.readText()).toContain(`${newCodes[0]}\n${newCodes[1]}`);
    expect(within(codes).getByText('Copied')).toBeInTheDocument();

    await user.click(within(codes).getByRole('button', { name: 'Download' }));
    expect(clicked).toHaveBeenCalledOnce();
    expect((clicked.mock.contexts[0] as HTMLAnchorElement).download).toBe('vaultly-recovery-codes.txt');

    await user.click(within(codes).getByRole('button', { name: 'Done' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(await screen.findByRole('button', { name: 'Turn off Authenticator app' })).toBeInTheDocument();
  });

  it('turns email codes on with the code sent to the inbox, without recovery codes', async () => {
    const user = userEvent.setup();
    const sent = fakeTwoFactorApi({ defaultMethod: null, enabled: [], recoveryCodesLeft: 0 });
    renderWithProviders(<TwoFactorCard />);

    await user.click(await screen.findByRole('button', { name: 'Turn on Email code' }));
    const setup = await screen.findByRole('dialog', { name: 'Turn on Email code' });
    expect(await within(setup).findByText('We sent a code to a***@example.com.')).toBeInTheDocument();
    expect(within(setup).getByText(/Resend code in [01]:\d\d/)).toBeInTheDocument();

    await user.type(within(setup).getByLabelText('Code'), goodCode);
    await user.click(within(setup).getByRole('button', { name: 'Turn on' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(await screen.findByRole('button', { name: 'Turn off Email code' })).toBeInTheDocument();
    expect(sent).toEqual([{ body: { code: goodCode }, path: '/api/auth/two-factor/methods/email/confirm' }]);
  });

  it('turns a method off once a recovery code confirms it is the user', async () => {
    const user = userEvent.setup();
    const sent = fakeTwoFactorApi({
      defaultMethod: 'authenticator',
      enabled: ['authenticator', 'email'],
      recoveryCodesLeft: 3,
    });
    renderWithProviders(<TwoFactorCard />);

    await user.click(await screen.findByRole('button', { name: 'Turn off Email code' }));
    const confirm = await screen.findByRole('dialog', { name: /Confirm it.s you/ });
    expect(within(confirm).getByText(/Verify it.s you to turn off Email code\./)).toBeInTheDocument();
    expect(await within(confirm).findByText('Enter the 6-digit code from your authenticator app.')).toBeInTheDocument();

    await user.click(within(confirm).getByRole('button', { name: 'Use a different method' }));
    expect(within(confirm).getByRole('button', { name: /Email code/ })).toBeInTheDocument();
    await user.click(within(confirm).getByRole('button', { name: /Recovery code/ }));
    expect(within(confirm).getByText('Enter one of your recovery codes.')).toBeInTheDocument();

    await user.type(within(confirm).getByLabelText('Code'), 'abcde-23456');
    await user.click(within(confirm).getByRole('button', { name: 'Confirm' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(await screen.findByRole('button', { name: 'Turn on Email code' })).toBeInTheDocument();
    expect(sent).toEqual([
      { body: { code: 'abcde-23456', isRecoveryCode: true }, path: '/api/auth/two-factor/methods/email/disable' },
    ]);
  });

  it('drops the recovery codes with the authenticator app, keeping email codes on', async () => {
    const user = userEvent.setup();
    fakeTwoFactorApi({ defaultMethod: 'authenticator', enabled: ['authenticator', 'email'], recoveryCodesLeft: 4 });
    renderWithProviders(<TwoFactorCard />);

    await user.click(await screen.findByRole('button', { name: 'Turn off Authenticator app' }));
    expect(within(methodRow('Email code')).queryByText('Recovery codes')).not.toBeInTheDocument();
    const confirm = await screen.findByRole('dialog', { name: /Confirm it.s you/ });
    await user.type(await within(confirm).findByLabelText('Code'), goodCode);
    await user.click(within(confirm).getByRole('button', { name: 'Confirm' }));

    expect(await screen.findByRole('button', { name: 'Turn on Authenticator app' })).toBeInTheDocument();
    expect(screen.queryByText('Recovery codes')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Generate new' })).not.toBeInTheDocument();
  });

  it('creates new recovery codes after the user confirms with their app', async () => {
    const user = userEvent.setup();
    fakeTwoFactorApi({ defaultMethod: 'authenticator', enabled: ['authenticator'], recoveryCodesLeft: 2 });
    renderWithProviders(<TwoFactorCard />);

    await user.click(await screen.findByRole('button', { name: 'Generate new' }));
    const confirm = await screen.findByRole('dialog', { name: /Confirm it.s you/ });
    await user.type(await within(confirm).findByLabelText('Code'), goodCode);
    await user.click(within(confirm).getByRole('button', { name: 'Confirm' }));

    const codes = await screen.findByRole('dialog', { name: 'Save your recovery codes' });
    expect(within(codes).getByText(newCodes[9]!)).toBeInTheDocument();
  });

  it('changes the default method', async () => {
    const sent = fakeTwoFactorApi({
      defaultMethod: 'authenticator',
      enabled: ['authenticator', 'email'],
      recoveryCodesLeft: 5,
    });
    renderWithProviders(<TwoFactorCard />);

    await pickOption(await screen.findByRole('combobox', { name: 'Default method' }), 'Email code');

    await waitFor(() => expect(within(methodRow('Email code')).getByText('Default')).toBeInTheDocument());
    expect(sent).toEqual([{ body: { method: 'email' }, path: '/api/auth/two-factor/default' }]);
  });

  it('says so when the settings cannot be loaded', async () => {
    renderWithProviders(<TwoFactorCard />);

    expect(await screen.findByText('Unable to load your two-step verification.')).toBeInTheDocument();
  });
});
