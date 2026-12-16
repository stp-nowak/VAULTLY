import { useQuery } from '@tanstack/react-query';
import { getRouteApi } from '@tanstack/react-router';

import { Card, CenteredScreen, Eyebrow, StatusNotice, type StatusTone } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { registrationQueryOptions } from '@/domain/registration';
import { CompleteRegistrationForm } from '@/features/complete-registration';

import { resolveCompleteRegistrationState, type CompleteRegistrationNotice } from '../model/completeRegistrationState';

const completeRegistrationRoute = getRouteApi('/complete-registration');

type NoticeKey = 'common:states.loading' | 'notices.invalidLink' | 'notices.loadFailed';

const notices: Record<CompleteRegistrationNotice, { key: NoticeKey; tone: StatusTone }> = {
  invalid: { key: 'notices.invalidLink', tone: 'error' },
  loadFailed: { key: 'notices.loadFailed', tone: 'error' },
  loading: { key: 'common:states.loading', tone: 'info' },
};

/** Where an emailed registration link lands: sets the name and password of the new account. */
export function CompleteRegistrationPage() {
  const { t } = useTranslation(['pages/complete-registration', 'common']);
  const { token } = completeRegistrationRoute.useSearch();
  const query = useQuery({ ...registrationQueryOptions(token ?? ''), enabled: token !== undefined });
  const state = resolveCompleteRegistrationState(token !== undefined, query);
  const notice = state.kind === 'ready' ? null : notices[state.kind];

  return (
    <CenteredScreen>
      <Card aria-labelledby="complete-registration-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="complete-registration-heading">
          {t('heading')}
        </h1>
        {state.kind === 'ready' && token !== undefined && (
          <CompleteRegistrationForm email={state.registration.email} token={token} />
        )}
        {notice !== null && <StatusNotice tone={notice.tone}>{t(notice.key)}</StatusNotice>}
      </Card>
    </CenteredScreen>
  );
}
