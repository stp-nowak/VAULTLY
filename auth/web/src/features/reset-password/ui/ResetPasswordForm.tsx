import { useMutation } from '@tanstack/react-query';
import { Link } from '@tanstack/react-router';

import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { maxPasswordLength, minPasswordLength } from '@/shared/lib';

import { resetPassword } from '../api/resetPassword';
import { resetPasswordErrorKey } from '../model/resetPasswordError';

interface ResetPasswordFormProps {
  requestId?: string;
  token: string;
}

const lengths = { max: String(maxPasswordLength), min: String(minPasswordLength) };

/** Sets a new password from a reset link, then points back to signing in. */
export function ResetPasswordForm({ requestId, token }: ResetPasswordFormProps) {
  const { t } = useTranslation(['features/reset-password', 'common']);
  const mutation = useMutation({ mutationFn: (password: string) => resetPassword({ password, token }) });

  return (
    <>
      {mutation.isSuccess && (
        <div className="grid gap-4">
          <StatusNotice tone="success">{t('changed')}</StatusNotice>
          {requestId !== undefined && (
            <Link
              className="text-center border-b border-line-strong pb-0.5 text-ink hover:border-accent justify-self-center"
              search={{ request: requestId }}
              to="/login"
            >
              {t('common:actions.signIn')}
            </Link>
          )}
          {requestId === undefined && <p className="text-sm text-muted">{t('signInFromApp')}</p>}
        </div>
      )}
      {!mutation.isSuccess && (
        <form
          aria-label={t('formLabel')}
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            mutation.mutate(String(new FormData(event.currentTarget).get('password') ?? ''));
          }}
        >
          <TextField
            autoComplete="new-password"
            label={t('newPassword')}
            maxLength={maxPasswordLength}
            minLength={minPasswordLength}
            name="password"
            required
            type="password"
          />
          <p className="-mt-2 text-sm text-muted">{t('passwordHint', lengths)}</p>
          {mutation.isError && (
            <StatusNotice tone="error">{t(resetPasswordErrorKey(mutation.error), lengths)}</StatusNotice>
          )}
          <Button disabled={mutation.isPending} type="submit">
            {mutation.isPending ? t('saving') : t('submit')}
          </Button>
        </form>
      )}
    </>
  );
}
