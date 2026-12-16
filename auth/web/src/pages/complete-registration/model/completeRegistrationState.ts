import type { QueryStatus } from '@tanstack/react-query';

import type { Registration } from '@/domain/registration';

/** Why the registration form cannot be shown (yet). */
export type CompleteRegistrationNotice = 'invalid' | 'loadFailed' | 'loading';

export type CompleteRegistrationState =
  { kind: 'ready'; registration: Registration } | { kind: CompleteRegistrationNotice };

const noticeByQueryStatus: Record<QueryStatus, CompleteRegistrationNotice> = {
  error: 'loadFailed',
  pending: 'loading',
  success: 'invalid',
};

/**
 * Derives what the page shows from the `token` search param and the registration query: the form for a link that
 * still works, otherwise a notice. A missing token is invalid without waiting for the (disabled) query.
 */
export function resolveCompleteRegistrationState(
  hasToken: boolean,
  query: { data: Registration | null | undefined; status: QueryStatus },
): CompleteRegistrationState {
  if (hasToken && query.data) {
    return { kind: 'ready', registration: query.data };
  }

  return { kind: hasToken ? noticeByQueryStatus[query.status] : 'invalid' };
}
