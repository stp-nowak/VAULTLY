import { queryOptions } from '@tanstack/react-query';

import { fetchJson, HttpError } from '@/shared/api';

import type { TwoFactorMethod, TwoFactorSettingsError } from '../model/twoFactor';
import { parseTwoFactorStatus } from './twoFactorParsers';

const base = '/api/auth/two-factor';

/** Two-step verification settings of the web API (web/src/api, feature Auth). */
export const twoFactorRoutes = {
  confirmSetup: (method: TwoFactorMethod) => `${base}/methods/${method}/confirm`,
  confirmation: `${base}/confirmation`,
  confirmationMethod: (method: TwoFactorMethod) => `${base}/confirmation/methods/${method}`,
  confirmationResend: (method: TwoFactorMethod) => `${base}/confirmation/methods/${method}/resend`,
  default: `${base}/default`,
  disable: (method: TwoFactorMethod) => `${base}/methods/${method}/disable`,
  recoveryCodes: `${base}/recovery-codes`,
  restartSetup: (method: TwoFactorMethod) => `${base}/methods/${method}/setup/restart`,
  setup: (method: TwoFactorMethod) => `${base}/methods/${method}/setup`,
  status: base,
} as const;

export const twoFactorQueryKeys = {
  all: ['identity', 'two-factor'] as const,
  confirmation: () => ['identity', 'two-factor', 'confirmation'] as const,
  setup: (method: TwoFactorMethod) => ['identity', 'two-factor', 'setup', method] as const,
  status: () => ['identity', 'two-factor', 'status'] as const,
};

export function twoFactorStatusQueryOptions() {
  return queryOptions({
    queryFn: async () => parseTwoFactorStatus(await fetchJson<unknown>(twoFactorRoutes.status)),
    queryKey: twoFactorQueryKeys.status(),
  });
}

const settingsErrors: readonly TwoFactorSettingsError[] = [
  'expired',
  'invalid_code',
  'invalid_input',
  'method_already_enabled',
  'method_not_enabled',
  'resend_too_soon',
  'too_many_attempts',
];

/** The refusal behind a failed settings call, or `null` when it failed for another reason. */
export function twoFactorSettingsErrorOf(error: unknown): TwoFactorSettingsError | null {
  if (!(error instanceof HttpError) || error.status !== 400) {
    return null;
  }

  return settingsErrors.find((known) => known === error.message) ?? null;
}
