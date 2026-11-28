import { createFileRoute } from '@tanstack/react-router';

import { ForgotPasswordPage } from '@/pages/forgot-password';
import { readSearchString } from '@/shared/lib';

interface ForgotPasswordSearch {
  request?: string;
}

export const Route = createFileRoute('/forgot-password')({
  validateSearch: (search): ForgotPasswordSearch => ({ request: readSearchString(search.request) }),
  component: ForgotPasswordPage,
});
