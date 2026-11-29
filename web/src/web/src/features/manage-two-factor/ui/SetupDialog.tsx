import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Dialog, StatusNotice } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { twoFactorQueryKeys, type TwoFactorMethod } from '@/domain/identity';

import { confirmSetup, startSetup } from '../api/twoFactorSettingsApi';
import { promptInstruction } from '../model/promptInstruction';
import { settingsErrorKey } from '../model/settingsErrorKey';
import { CodeEntry } from './CodeEntry';
import { QrKey } from './QrKey';

interface SetupDialogProps {
  method: TwoFactorMethod;
  onClose: () => void;
  /** The method is on; `recoveryCodes` holds new codes to show once (empty when it gives none). */
  onTurnedOn: (recoveryCodes: string[]) => void;
}

/** Turns a method on: shows what its setup asks for (a QR code, a sent code) and checks the code. */
export function SetupDialog({ method, onClose, onTurnedOn }: SetupDialogProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'domain/identity', 'common']);
  const queryClient = useQueryClient();
  const queryKey = twoFactorQueryKeys.setup(method);

  // Opening the setup again shows the one already started, so the POST is safe to run as a query.
  const setup = useQuery({
    gcTime: 0,
    queryFn: () => startSetup(method, false),
    queryKey,
    retry: false,
    staleTime: Infinity,
  });
  const restart = useMutation({
    mutationFn: () => startSetup(method, true),
    onSuccess: (started) => queryClient.setQueryData(queryKey, started),
  });
  const confirm = useMutation({
    mutationFn: (code: string) => confirmSetup(method, code),
    onSuccess: async (recoveryCodes) => {
      await queryClient.invalidateQueries({ queryKey: twoFactorQueryKeys.status() });
      onTurnedOn(recoveryCodes);
    },
  });

  const methodName = t(`domain/identity:twoFactorMethods.${method}.label`);
  const prompt = setup.data?.prompt;
  const instruction = prompt ? promptInstruction(prompt) : null;
  const resendAvailableAt = setup.data?.resendAvailableAt ?? null;

  return (
    <Dialog
      closeLabel={t('common:actions.close')}
      onClose={onClose}
      open
      title={t('setup.heading', { method: methodName })}
    >
      <div className="grid gap-4">
        {setup.isPending && <StatusNotice>{t('setup.loading')}</StatusNotice>}
        {setup.isError && <StatusNotice tone="error">{t(settingsErrorKey(setup.error))}</StatusNotice>}
        {prompt?.kind === 'scan_qr_code' && <QrKey secret={prompt.key} uri={prompt.keyUri} />}
        {instruction !== null && (
          <CodeEntry
            error={confirm.error ?? restart.error}
            instruction={t(instruction.key, {
              destination: instruction.destination,
              source: t(`domain/identity:twoFactorMethods.${method}.source`),
            })}
            isPending={confirm.isPending}
            onCancel={onClose}
            onSubmit={(code) => confirm.mutate(code)}
            pendingLabel={t('setup.submitting')}
            resend={
              resendAvailableAt === null
                ? undefined
                : { availableAt: resendAvailableAt, isPending: restart.isPending, onResend: () => restart.mutate() }
            }
            submitLabel={t('setup.submit')}
          />
        )}
      </div>
    </Dialog>
  );
}
