import { useQuery } from '@tanstack/react-query';
import { Card, Eyebrow, StatusNotice } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { twoFactorStatusQueryOptions, type TwoFactorMethod } from '@/domain/identity';

import { ConfirmChangeDialog, type AccountChange } from './ConfirmChangeDialog';
import { RecoveryCodesDialog } from './RecoveryCodesDialog';
import { SetupDialog } from './SetupDialog';
import { TwoFactorSettings } from './TwoFactorSettings';

type OpenDialog =
  | { change: AccountChange; kind: 'confirm' }
  | { codes: string[]; kind: 'codes' }
  | { kind: 'setup'; method: TwoFactorMethod }
  | null;

/** Settings → two-step verification: turn methods on and off, pick the default, renew recovery codes. */
export function TwoFactorCard() {
  const { t } = useTranslation('features/manage-two-factor');
  const status = useQuery(twoFactorStatusQueryOptions());
  const [dialog, setDialog] = useState<OpenDialog>(null);

  const close = () => setDialog(null);
  const showCodes = (codes: string[]) => setDialog(codes.length > 0 ? { codes, kind: 'codes' } : null);

  return (
    <Card aria-labelledby="two-factor-heading">
      <div className="grid gap-2">
        <Eyebrow>{t('eyebrow')}</Eyebrow>
        <h2 className="text-2xl" id="two-factor-heading">
          {t('heading')}
        </h2>
        <p className="text-muted">{t('intro')}</p>
      </div>

      {status.isPending && <StatusNotice>{t('loading')}</StatusNotice>}
      {status.isError && <StatusNotice tone="error">{t('loadFailed')}</StatusNotice>}
      {status.data && (
        <TwoFactorSettings
          onChange={(change) => setDialog({ change, kind: 'confirm' })}
          onTurnOn={(method) => setDialog({ kind: 'setup', method })}
          status={status.data}
        />
      )}

      {dialog?.kind === 'setup' && <SetupDialog method={dialog.method} onClose={close} onTurnedOn={showCodes} />}
      {dialog?.kind === 'confirm' && <ConfirmChangeDialog change={dialog.change} onClose={close} onDone={showCodes} />}
      {dialog?.kind === 'codes' && <RecoveryCodesDialog codes={dialog.codes} onClose={close} />}
    </Card>
  );
}
