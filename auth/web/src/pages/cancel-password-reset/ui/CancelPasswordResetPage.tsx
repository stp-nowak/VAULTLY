import { getRouteApi } from '@tanstack/react-router';

import { Card, CenteredScreen, Eyebrow, StatusNotice } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { CancelPasswordReset } from '@/features/cancel-password-reset';
import { useConsumedSearchParam } from '@/shared/lib';

const cancelPasswordResetRoute = getRouteApi('/cancel-password-reset');

/** Where the "didn't ask for this?" link of a reset email lands. */
export function CancelPasswordResetPage() {
  const { t } = useTranslation(['pages/cancel-password-reset', 'common']);
  const { token: linkToken } = cancelPasswordResetRoute.useSearch();
  const token = useConsumedSearchParam('token', linkToken);

  return (
    <CenteredScreen>
      <Card aria-labelledby="cancel-password-reset-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="cancel-password-reset-heading">
          {t('heading')}
        </h1>
        {token !== undefined && <CancelPasswordReset token={token} />}
        {token === undefined && <StatusNotice tone="error">{t('invalidLink')}</StatusNotice>}
      </Card>
    </CenteredScreen>
  );
}
