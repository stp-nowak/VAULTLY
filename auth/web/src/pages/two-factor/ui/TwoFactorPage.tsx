import { useQuery } from '@tanstack/react-query';
import { getRouteApi, Link } from '@tanstack/react-router';

import { Card, CenteredScreen, Eyebrow, StatusNotice, type StatusTone } from '@vaultly/ui';
import { useEffect } from 'react';
import { useTranslation } from 'react-i18next';

import { twoFactorChallengeQueryOptions } from '@/domain/authorization-request';
import { TwoFactorStep } from '@/features/verify-two-factor';
import { navigateToUrl } from '@/shared/lib';

import { resolveTwoFactorPageState, type TwoFactorPageNotice } from '../model/twoFactorPageState';

const twoFactorRoute = getRouteApi('/two-factor');

type NoticeKey =
  | 'common:states.loading'
  | 'domain/authorization-request:invalidLink'
  | 'notices.expired'
  | 'notices.loadFailed'
  | 'notices.signingIn';

const notices: Record<TwoFactorPageNotice, { key: NoticeKey; tone: StatusTone }> = {
  expired: { key: 'notices.expired', tone: 'error' },
  invalid: { key: 'domain/authorization-request:invalidLink', tone: 'error' },
  loadFailed: { key: 'notices.loadFailed', tone: 'error' },
  loading: { key: 'common:states.loading', tone: 'info' },
  redirecting: { key: 'notices.signingIn', tone: 'info' },
};

/**
 * The second step of a sign-in for a user with two-factor sign-in on. Reached after the password form, or straight
 * from a provider's callback; a browser the user trusts goes on to the app without a code.
 */
export function TwoFactorPage() {
  const { t } = useTranslation(['pages/two-factor', 'domain/authorization-request', 'common']);
  const { request: requestId } = twoFactorRoute.useSearch();
  const query = useQuery({ ...twoFactorChallengeQueryOptions(requestId ?? ''), enabled: requestId !== undefined });
  const state = resolveTwoFactorPageState(requestId !== undefined, query);
  const redirectUrl = query.data?.kind === 'redirect' ? query.data.url : null;

  useEffect(() => {
    if (redirectUrl !== null) {
      navigateToUrl(redirectUrl);
    }
  }, [redirectUrl]);

  return (
    <CenteredScreen>
      <Card aria-labelledby="two-factor-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="two-factor-heading">
          {t('heading')}
        </h1>
        {state.kind === 'ready' && requestId !== undefined && (
          <TwoFactorStep challenge={state.challenge} requestId={requestId} />
        )}
        {state.kind !== 'ready' && (
          <StatusNotice tone={notices[state.kind].tone}>{t(notices[state.kind].key)}</StatusNotice>
        )}
        {requestId !== undefined && (
          <Link className="text-sm text-muted hover:text-ink" search={{ request: requestId }} to="/login">
            {t('backToSignIn')}
          </Link>
        )}
      </Card>
    </CenteredScreen>
  );
}
