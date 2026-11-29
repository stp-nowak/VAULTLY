import { queryOptions } from '@tanstack/react-query';

import { fetchJson } from '@/shared/api';

import type { OpenedTwoFactorChallenge, TwoFactorChallenge, TwoFactorMethod } from '../model/twoFactor';
import { parseSignInResponse } from './parsers';
import { parseOpenedTwoFactorChallenge, parseTwoFactorChallenge } from './twoFactorParsers';

const base = (requestId: string) => `/api/authorization-requests/${encodeURIComponent(requestId)}/two-factor`;

/** Two-factor endpoints of a sign-in; every call needs the challenge cookie the first step set. */
export const twoFactorRoutes = {
  method: (requestId: string, method: TwoFactorMethod) => `${base(requestId)}/methods/${method}`,
  open: base,
  recoveryCode: (requestId: string) => `${base(requestId)}/recovery-code`,
  resend: (requestId: string, method: TwoFactorMethod) => `${base(requestId)}/methods/${method}/resend`,
  verify: (requestId: string) => `${base(requestId)}/verify`,
} as const;

function post(url: string, body?: unknown): Promise<unknown> {
  return fetchJson<unknown>(url, {
    body: body === undefined ? undefined : JSON.stringify(body),
    headers: { 'Content-Type': 'application/json' },
    method: 'POST',
  });
}

/** Opens the two-factor page; may send a code (e.g. by email), so it is a POST, but repeating it sends nothing new. */
export async function openTwoFactorChallenge(requestId: string): Promise<OpenedTwoFactorChallenge> {
  return parseOpenedTwoFactorChallenge(await post(twoFactorRoutes.open(requestId)));
}

/** Switches to another method (keeping a code already sent for it) or, with `resend`, sends a new code. */
export async function startTwoFactorStep(
  requestId: string,
  method: TwoFactorMethod,
  resend: boolean,
): Promise<TwoFactorChallenge> {
  const url = resend ? twoFactorRoutes.resend(requestId, method) : twoFactorRoutes.method(requestId, method);
  return parseTwoFactorChallenge(await post(url));
}

export interface TwoFactorCode {
  code: string;
  /** Skip the two-factor step on this browser for a while. */
  trustDevice: boolean;
}

/** Checks a code of the active method; resolves to where the browser goes next. */
export async function verifyTwoFactorCode(requestId: string, code: TwoFactorCode): Promise<string> {
  return parseSignInResponse(await post(twoFactorRoutes.verify(requestId), code));
}

/** Uses a recovery code instead of a method; resolves to where the browser goes next. */
export async function redeemRecoveryCode(requestId: string, code: TwoFactorCode): Promise<string> {
  return parseSignInResponse(await post(twoFactorRoutes.recoveryCode(requestId), code));
}

export const twoFactorQueryKeys = {
  challenge: (requestId: string) => ['authorization-request', requestId, 'two-factor'] as const,
};

/** The two-factor page's challenge. Opened once per page: never refetched in the background. */
export function twoFactorChallengeQueryOptions(requestId: string) {
  return queryOptions({
    gcTime: 0,
    queryFn: () => openTwoFactorChallenge(requestId),
    queryKey: twoFactorQueryKeys.challenge(requestId),
    refetchOnWindowFocus: false,
    retry: false,
    staleTime: Infinity,
  });
}
