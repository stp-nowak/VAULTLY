import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { requestPasswordReset } from '../api/requestPasswordReset';
import { requestResetErrorKey } from '../model/requestResetError';

interface PasswordResetRequestFormProps {
  requestId?: string;
}

/** Asks for a reset link by email; afterwards it says the same thing whether or not the email has an account. */
export function PasswordResetRequestForm({ requestId }: PasswordResetRequestFormProps) {
  const { t } = useTranslation(['features/request-password-reset', 'common']);
  const mutation = useMutation({
    mutationFn: (email: string) => requestPasswordReset({ email, request: requestId }),
  });

  return (
    <>
      {mutation.isSuccess && <StatusNotice tone="info">{t('sent')}</StatusNotice>}
      {!mutation.isSuccess && (
        <form
          aria-label={t('formLabel')}
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            mutation.mutate(String(new FormData(event.currentTarget).get('email') ?? ''));
          }}
        >
          <TextField autoComplete="email" label={t('common:fields.email')} name="email" required type="email" />
          {mutation.isError && <StatusNotice tone="error">{t(requestResetErrorKey(mutation.error))}</StatusNotice>}
          <Button disabled={mutation.isPending} type="submit">
            {mutation.isPending ? t('sending') : t('submit')}
          </Button>
        </form>
      )}
    </>
  );
}
