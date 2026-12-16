import { createFileRoute } from '@tanstack/react-router';

import { CompleteRegistrationPage } from '@/pages/complete-registration';
import { readSearchString } from '@/shared/lib';

interface CompleteRegistrationSearch {
  token?: string;
}

export const Route = createFileRoute('/complete-registration')({
  validateSearch: (search): CompleteRegistrationSearch => ({ token: readSearchString(search.token) }),
  component: CompleteRegistrationPage,
});
