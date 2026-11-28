import { createFileRoute } from '@tanstack/react-router';

import { ResetPasswordPage } from '@/pages/reset-password';
import { readSearchString } from '@/shared/lib';

interface ResetPasswordSearch {
  request?: string;
  token?: string;
}

export const Route = createFileRoute('/reset-password')({
  validateSearch: (search): ResetPasswordSearch => ({
    request: readSearchString(search.request),
    token: readSearchString(search.token),
  }),
  component: ResetPasswordPage,
});
