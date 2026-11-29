import {
  parseRecoveryCodes,
  parseTwoFactorConfirmation,
  parseTwoFactorSetup,
  twoFactorRoutes,
  type TwoFactorConfirmation,
  type TwoFactorMethod,
  type TwoFactorSetup,
} from '@/domain/identity';
import { fetchJson, sendJson } from '@/shared/api';

/** The code that confirms a change: from the confirmation's active method, or a recovery code. */
export interface AccountChangeCode {
  code: string;
  isRecoveryCode: boolean;
}

/** Starts turning a method on, or shows the setup already started; `restart` starts over (sends a new code). */
export async function startSetup(method: TwoFactorMethod, restart: boolean): Promise<TwoFactorSetup> {
  const route = restart ? twoFactorRoutes.restartSetup(method) : twoFactorRoutes.setup(method);
  return parseTwoFactorSetup(await fetchJson<unknown>(route, { method: 'POST' }));
}

/** Turns the method on; resolves to new recovery codes when it gives them (empty otherwise). */
export async function confirmSetup(method: TwoFactorMethod, code: string): Promise<string[]> {
  return parseRecoveryCodes(
    await sendJson<unknown>(twoFactorRoutes.confirmSetup(method), 'POST', { code }),
    'recoveryCodes',
  );
}

export function chooseDefaultMethod(method: TwoFactorMethod): Promise<null> {
  return sendJson<null>(twoFactorRoutes.default, 'PUT', { method });
}

/** Opens "confirm it's you": the pending step, or `method` (keeping a code already sent unless `resend`). */
export async function startConfirmation(
  method: TwoFactorMethod | null,
  resend: boolean,
): Promise<TwoFactorConfirmation> {
  const route =
    method === null
      ? twoFactorRoutes.confirmation
      : resend
        ? twoFactorRoutes.confirmationResend(method)
        : twoFactorRoutes.confirmationMethod(method);
  return parseTwoFactorConfirmation(await fetchJson<unknown>(route, { method: 'POST' }));
}

export function disableMethod(method: TwoFactorMethod, code: AccountChangeCode): Promise<null> {
  return sendJson<null>(twoFactorRoutes.disable(method), 'POST', code);
}

export async function replaceRecoveryCodes(code: AccountChangeCode): Promise<string[]> {
  return parseRecoveryCodes(await sendJson<unknown>(twoFactorRoutes.recoveryCodes, 'POST', code), 'codes');
}
