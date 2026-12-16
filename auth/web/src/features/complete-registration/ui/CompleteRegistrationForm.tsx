import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { maxPasswordLength, minPasswordLength, navigateToUrl } from '@/shared/lib';

import { completeRegistration } from '../api/completeRegistration';
import { completeRegistrationErrorKey } from '../model/completeRegistrationError';

interface CompleteRegistrationFormProps {
  email: string;
  token: string;
}

const lengths = { max: String(maxPasswordLength), min: String(minPasswordLength) };

/** Sets the name and password of the account an emailed link creates; then the browser leaves for the app. */
export function CompleteRegistrationForm({ email, token }: CompleteRegistrationFormProps) {
  const { t } = useTranslation(['features/complete-registration', 'common']);
  const mutation = useMutation({
    mutationFn: (details: { name: string; password: string }) => completeRegistration({ ...details, token }),
    onSuccess: (redirectUrl) => {
      if (redirectUrl !== null) {
        navigateToUrl(redirectUrl);
      }
    },
  });
  const isReadyWithoutSignIn = mutation.isSuccess && mutation.data === null;
  const isBusy = mutation.isPending || mutation.isSuccess;

  return (
    <>
      {isReadyWithoutSignIn && <StatusNotice tone="success">{t('readySignInFromApp')}</StatusNotice>}
      {!isReadyWithoutSignIn && (
        <form
          aria-label={t('formLabel')}
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            const form = new FormData(event.currentTarget);
            mutation.mutate({ name: String(form.get('name') ?? ''), password: String(form.get('password') ?? '') });
          }}
        >
          <TextField autoComplete="username" label={t('common:fields.email')} name="email" readOnly value={email} />
          <TextField autoComplete="name" label={t('common:fields.name')} name="name" required />
          <TextField
            autoComplete="new-password"
            label={t('common:fields.password')}
            maxLength={maxPasswordLength}
            minLength={minPasswordLength}
            name="password"
            required
            type="password"
          />
          <p className="-mt-2 text-sm text-muted">{t('passwordHint', lengths)}</p>
          {mutation.isError && (
            <StatusNotice tone="error">{t(completeRegistrationErrorKey(mutation.error), lengths)}</StatusNotice>
          )}
          <Button disabled={isBusy} type="submit">
            {isBusy ? t('creating') : t('submit')}
          </Button>
        </form>
      )}
    </>
  );
}
