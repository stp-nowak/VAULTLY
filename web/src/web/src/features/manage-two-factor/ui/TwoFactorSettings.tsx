import { useMutation, useQueryClient } from '@tanstack/react-query';
import { Badge, Button, Select, StatusNotice } from '@vaultly/ui';
import { useId } from 'react';
import { useTranslation } from 'react-i18next';

import { twoFactorQueryKeys, type TwoFactorMethod, type TwoFactorStatus } from '@/domain/identity';

import { chooseDefaultMethod } from '../api/twoFactorSettingsApi';
import { methodRows } from '../model/methodRows';
import type { AccountChange } from './ConfirmChangeDialog';

interface TwoFactorSettingsProps {
  onChange: (change: AccountChange) => void;
  onTurnOn: (method: TwoFactorMethod) => void;
  status: TwoFactorStatus;
}

/** The user's methods with On/Off, the default method and, in the method they back up, recovery codes. */
export function TwoFactorSettings({ onChange, onTurnOn, status }: TwoFactorSettingsProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'domain/identity']);
  const queryClient = useQueryClient();
  const defaultLabelId = useId();
  const chooseDefault = useMutation({
    mutationFn: chooseDefaultMethod,
    onSuccess: () => queryClient.invalidateQueries({ queryKey: twoFactorQueryKeys.status() }),
  });
  const label = (method: TwoFactorMethod) => t(`domain/identity:twoFactorMethods.${method}.label`);

  return (
    <div className="grid gap-4">
      <ul className="grid gap-3">
        {methodRows(status).map((row) => (
          <li className="grid gap-4 rounded-[1.25rem] border border-line bg-surface p-4" key={row.method}>
            <div className="flex flex-wrap items-center gap-3">
              <div className="grid min-w-0 basis-full gap-1 sm:basis-0 sm:flex-1">
                <p className="font-bold">{label(row.method)}</p>
                <p className="text-sm text-muted">{t(`domain/identity:twoFactorMethods.${row.method}.description`)}</p>
              </div>
              {row.isDefault && <Badge tone="accent">{t('methodState.default')}</Badge>}
              <Badge>{row.isOn ? t('methodState.on') : t('methodState.off')}</Badge>
              {row.isOn && (
                <Button
                  aria-label={t('turnOffLabel', { method: label(row.method) })}
                  onClick={() => onChange({ kind: 'disable', method: row.method })}
                  variant="ghost"
                >
                  {t('turnOff')}
                </Button>
              )}
              {!row.isOn && (
                <Button
                  aria-label={t('turnOnLabel', { method: label(row.method) })}
                  onClick={() => onTurnOn(row.method)}
                  variant="secondary"
                >
                  {t('turnOn')}
                </Button>
              )}
            </div>
            {row.hasRecoveryCodes && (
              <RecoveryCodes left={status.recoveryCodesLeft} onReplace={() => onChange({ kind: 'replace_codes' })} />
            )}
          </li>
        ))}
      </ul>

      {status.enabledMethods.length > 1 && status.defaultMethod !== null && (
        <div className="flex flex-wrap items-center gap-3">
          <span id={defaultLabelId}>{t('defaultMethod')}</span>
          <Select
            aria-labelledby={defaultLabelId}
            className="min-w-56"
            disabled={chooseDefault.isPending}
            onValueChange={(method) => chooseDefault.mutate(method)}
            options={status.enabledMethods.map((method) => ({ label: label(method), value: method }))}
            value={status.defaultMethod}
          />
        </div>
      )}
      {chooseDefault.isError && <StatusNotice tone="error">{t('defaultFailed')}</StatusNotice>}
    </div>
  );
}

function RecoveryCodes({ left, onReplace }: { left: number; onReplace: () => void }) {
  const { t } = useTranslation('features/manage-two-factor');
  return (
    <div className="flex flex-wrap items-center gap-3 border-t border-line pt-4">
      <div className="grid min-w-0 basis-full gap-1 sm:basis-0 sm:flex-1">
        <p className="font-bold">{t('recovery.title')}</p>
        <p className="text-sm text-muted">{left > 0 ? t('recovery.left', { count: left }) : t('recovery.none')}</p>
      </div>
      <Button onClick={onReplace} variant="secondary">
        {t('recovery.replace')}
      </Button>
    </div>
  );
}
