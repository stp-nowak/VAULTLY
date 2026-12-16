import { queryOptions } from '@tanstack/react-query';

import { lookUpRegistration } from './registrationApi';

/** Query keys of the registration domain. */
export const registrationQueryKeys = {
  byToken: (token: string) => ['registration', token] as const,
};

/** The registration of an emailed link; `null` data means the link is no longer valid. */
export function registrationQueryOptions(token: string) {
  return queryOptions({
    queryFn: () => lookUpRegistration(token),
    queryKey: registrationQueryKeys.byToken(token),
  });
}
