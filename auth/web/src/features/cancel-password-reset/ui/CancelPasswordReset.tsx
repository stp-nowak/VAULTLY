import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { signInFailureOf } from '@/domain/authorization-request';

import { cancelPasswordReset } from '../api/cancelPasswordReset';

interface CancelPasswordResetProps {
  token: string;
}

/**
 * Cancels a reset link only on a button press: mail scanners open links in emails, so loading the page must not
 * change anything.
 */
export function CancelPasswordReset({ token }: CancelPasswordResetProps) {
  const { t } = useTranslation(['features/cancel-password-reset', 'common']);
  const mutation = useMutation({ mutationFn: () => cancelPasswordReset(token) });
  const errorKey = signInFailureOf(mutation.error) === 'rate_limited' ? 'common:errors.tooManyAttempts' : 'failed';

  return (
    <>
      {mutation.isSuccess && <StatusNotice tone="success">{t('cancelled')}</StatusNotice>}
      {!mutation.isSuccess && (
        <div className="grid gap-4">
          <p className="text-muted">{t('explanation')}</p>
          {mutation.isError && <StatusNotice tone="error">{t(errorKey)}</StatusNotice>}
          <Button disabled={mutation.isPending} onClick={() => mutation.mutate()}>
            {mutation.isPending ? t('cancelling') : t('cancel')}
          </Button>
        </div>
      )}
    </>
  );
}
