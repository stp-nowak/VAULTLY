import { createFileRoute } from '@tanstack/react-router';

import { CancelPasswordResetPage } from '@/pages/cancel-password-reset';
import { readSearchString } from '@/shared/lib';

interface CancelPasswordResetSearch {
  token?: string;
}

export const Route = createFileRoute('/cancel-password-reset')({
  validateSearch: (search): CancelPasswordResetSearch => ({ token: readSearchString(search.token) }),
  component: CancelPasswordResetPage,
});
