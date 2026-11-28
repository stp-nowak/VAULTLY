import { getRouteApi, Link } from '@tanstack/react-router';

import { Card, CenteredScreen, Eyebrow, StatusNotice } from '@vaultly/ui';
import { Trans, useTranslation } from 'react-i18next';

import { ResetPasswordForm } from '@/features/reset-password';
import { useConsumedSearchParam } from '@/shared/lib';

const resetPasswordRoute = getRouteApi('/reset-password');

/** Where an emailed reset link lands: sets a new password, or says the link is unusable when it has no token. */
export function ResetPasswordPage() {
  const { t } = useTranslation(['pages/reset-password', 'common']);
  const { request, token: linkToken } = resetPasswordRoute.useSearch();
  const token = useConsumedSearchParam('token', linkToken);

  return (
    <CenteredScreen>
      <Card aria-labelledby="reset-password-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="reset-password-heading">
          {t('heading')}
        </h1>
        {token !== undefined && <ResetPasswordForm requestId={request} token={token} />}
        {token === undefined && (
          <StatusNotice tone="error">
            <Trans
              components={{
                action: <Link className="underline" search={{ request }} to="/forgot-password" />,
              }}
              i18nKey="invalidLink"
              t={t}
            />
          </StatusNotice>
        )}
      </Card>
    </CenteredScreen>
  );
}
