import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { startRegistration } from '../api/startRegistration';
import { startRegistrationErrorKey } from '../model/startRegistrationError';
import { TurnstileWidget } from './TurnstileWidget';

interface StartRegistrationFormProps {
  captchaSiteKey: string;
  requestId: string;
}

/** Asks for the email that gets the link to finish creating the account; afterwards it says to check the inbox. */
export function StartRegistrationForm({ captchaSiteKey, requestId }: StartRegistrationFormProps) {
  const { t } = useTranslation(['features/start-registration', 'domain/authorization-request', 'common']);
  const [captchaToken, setCaptchaToken] = useState<string | null>(null);
  const [captchaResets, setCaptchaResets] = useState(0);
  const mutation = useMutation({
    mutationFn: (email: string) => startRegistration(requestId, { captchaToken: captchaToken ?? '', email }),
    onError: () => setCaptchaResets((count) => count + 1),
  });

  return (
    <>
      {mutation.isSuccess && <StatusNotice tone="info">{t('sent', { email: mutation.variables })}</StatusNotice>}
      {!mutation.isSuccess && (
        <form
          aria-label={t('formLabel')}
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            if (captchaToken !== null) {
              mutation.mutate(String(new FormData(event.currentTarget).get('email') ?? ''));
            }
          }}
        >
          <TextField autoComplete="email" label={t('common:fields.email')} name="email" required type="email" />
          <TurnstileWidget onToken={setCaptchaToken} resetSignal={captchaResets} siteKey={captchaSiteKey} />
          {mutation.isError && <StatusNotice tone="error">{t(startRegistrationErrorKey(mutation.error))}</StatusNotice>}
          <Button disabled={mutation.isPending || captchaToken === null} type="submit">
            {mutation.isPending ? t('sending') : t('submit')}
          </Button>
        </form>
      )}
    </>
  );
}
