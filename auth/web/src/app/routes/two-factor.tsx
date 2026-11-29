import { createFileRoute } from '@tanstack/react-router';

import { TwoFactorPage } from '@/pages/two-factor';
import { readSearchString } from '@/shared/lib';

interface TwoFactorSearch {
  request?: string;
}

// No loader prefetch: opening the challenge may email a code, so only the page itself opens it.
export const Route = createFileRoute('/two-factor')({
  validateSearch: (search): TwoFactorSearch => ({ request: readSearchString(search.request) }),
  component: TwoFactorPage,
});
