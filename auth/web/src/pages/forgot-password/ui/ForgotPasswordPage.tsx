import { getRouteApi, Link } from '@tanstack/react-router';

import { Card, CenteredScreen, Eyebrow } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { PasswordResetRequestForm } from '@/features/request-password-reset';

const forgotPasswordRoute = getRouteApi('/forgot-password');

/** Asks for a password reset link, optionally returning to the sign-in the user came from. */
export function ForgotPasswordPage() {
  const { t } = useTranslation(['pages/forgot-password', 'common']);
  const { request } = forgotPasswordRoute.useSearch();

  return (
    <CenteredScreen>
      <Card aria-labelledby="forgot-password-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="forgot-password-heading">
          {t('heading')}
        </h1>
        <p className="text-muted">{t('intro')}</p>
        <PasswordResetRequestForm requestId={request} />
        {request !== undefined && (
          <p className="text-center text-sm text-muted">
            <Link
              className="border-b border-line-strong pb-0.5 text-ink hover:border-accent"
              search={{ request }}
              to="/login"
            >
              {t('backToSignIn')}
            </Link>
          </p>
        )}
      </Card>
    </CenteredScreen>
  );
}
