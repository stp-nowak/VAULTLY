import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { maxPasswordLength, minPasswordLength, navigateToUrl } from '@/shared/lib';

import { registerWithPassword, type Registration } from '../api/registerWithPassword';
import { registrationErrorKey } from '../model/registrationError';
import { TurnstileWidget } from './TurnstileWidget';

interface RegistrationFormProps {
  captchaSiteKey: string;
  requestId: string;
}

/** Creates an account with name, email and password; on success the browser leaves for the app. */
export function RegistrationForm({ captchaSiteKey, requestId }: RegistrationFormProps) {
  const { t } = useTranslation(['features/register-with-password', 'domain/authorization-request', 'common']);
  const [captchaToken, setCaptchaToken] = useState<string | null>(null);
  const [captchaResets, setCaptchaResets] = useState(0);
  const mutation = useMutation({
    mutationFn: (registration: Registration) => registerWithPassword(requestId, registration),
    onError: () => setCaptchaResets((count) => count + 1),
    onSuccess: (redirectUrl) => navigateToUrl(redirectUrl),
  });
  const isBusy = mutation.isPending || mutation.isSuccess;

  return (
    <form
      aria-label={t('formLabel')}
      className="grid gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        if (captchaToken === null) {
          return;
        }
        const form = new FormData(event.currentTarget);
        mutation.mutate({
          captchaToken,
          email: String(form.get('email') ?? ''),
          name: String(form.get('name') ?? ''),
          password: String(form.get('password') ?? ''),
        });
      }}
    >
      <TextField autoComplete="name" label={t('common:fields.name')} name="name" required />
      <TextField autoComplete="email" label={t('common:fields.email')} name="email" required type="email" />
      <TextField
        autoComplete="new-password"
        label={t('common:fields.password')}
        maxLength={maxPasswordLength}
        minLength={minPasswordLength}
        name="password"
        required
        type="password"
      />
      <p className="-mt-2 text-sm text-muted">{t('passwordHint', { min: String(minPasswordLength) })}</p>
      <TurnstileWidget onToken={setCaptchaToken} resetSignal={captchaResets} siteKey={captchaSiteKey} />
      {mutation.isError && (
        <StatusNotice tone="error">
          {t(registrationErrorKey(mutation.error), { min: String(minPasswordLength) })}
        </StatusNotice>
      )}
      <Button disabled={isBusy || captchaToken === null} type="submit">
        {isBusy ? t('creating') : t('submit')}
      </Button>
    </form>
  );
}
