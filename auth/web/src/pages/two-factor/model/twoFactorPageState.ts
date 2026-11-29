import {
  signInFailureOf,
  type OpenedTwoFactorChallenge,
  type TwoFactorChallenge,
} from '@/domain/authorization-request';

export type TwoFactorPageNotice = 'expired' | 'invalid' | 'loadFailed' | 'loading' | 'redirecting';

export type TwoFactorPageState = { challenge: TwoFactorChallenge; kind: 'ready' } | { kind: TwoFactorPageNotice };

interface ChallengeQuery {
  data: OpenedTwoFactorChallenge | undefined;
  error: unknown;
  status: 'error' | 'pending' | 'success';
}

const expiredFailures = new Set(['challenge_expired', 'request_expired']);

/** What the two-factor page shows for its `request` search param and the opened challenge. */
export function resolveTwoFactorPageState(hasRequest: boolean, query: ChallengeQuery): TwoFactorPageState {
  if (!hasRequest) {
    return { kind: 'invalid' };
  }

  if (query.status === 'error') {
    return { kind: expiredFailures.has(signInFailureOf(query.error)) ? 'expired' : 'loadFailed' };
  }

  if (query.data === undefined) {
    return { kind: 'loading' };
  }

  return query.data.kind === 'challenge' ? { challenge: query.data.challenge, kind: 'ready' } : { kind: 'redirecting' };
}
