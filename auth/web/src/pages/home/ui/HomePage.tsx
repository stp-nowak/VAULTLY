import { Card, CenteredScreen, Eyebrow } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

/** The login UI opened directly: signing in always starts from an app, so this only says where to go. */
export function HomePage() {
  const { t } = useTranslation(['pages/home', 'common']);

  return (
    <CenteredScreen>
      <Card aria-labelledby="home-heading" size="hero">
        <Eyebrow>{t('common:brand.name')}</Eyebrow>
        <h1 className="text-3xl" id="home-heading">
          {t('heading')}
        </h1>
        <p className="text-muted">{t('body')}</p>
      </Card>
    </CenteredScreen>
  );
}
