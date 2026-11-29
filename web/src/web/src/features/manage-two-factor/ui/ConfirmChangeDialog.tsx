import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Dialog, StatusNotice } from '@vaultly/ui';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import { twoFactorQueryKeys, type TwoFactorConfirmation, type TwoFactorMethod } from '@/domain/identity';

import {
  disableMethod,
  replaceRecoveryCodes,
  startConfirmation,
  type AccountChangeCode,
} from '../api/twoFactorSettingsApi';
import { promptInstruction } from '../model/promptInstruction';
import { settingsErrorKey } from '../model/settingsErrorKey';
import { CodeEntry } from './CodeEntry';
import { MethodChoice, type VerifyOption } from './MethodChoice';

/** A change of two-step verification that needs the user to confirm it is them. */
export type AccountChange = { kind: 'disable'; method: TwoFactorMethod } | { kind: 'replace_codes' };

interface ConfirmChangeDialogProps {
  change: AccountChange;
  onClose: () => void;
  /** The change is made; `recoveryCodes` holds new codes to show once (empty for other changes). */
  onDone: (recoveryCodes: string[]) => void;
}

function otherOptions(confirmation: TwoFactorConfirmation, usingRecoveryCode: boolean): VerifyOption[] {
  const methods = confirmation.methods.filter((method) => usingRecoveryCode || method !== confirmation.activeMethod);
  return confirmation.recoveryCodes && !usingRecoveryCode ? [...methods, 'recovery_code'] : methods;
}

/** "Confirm it's you": a code from the default method, another method or a recovery code, then the change. */
export function ConfirmChangeDialog({ change, onClose, onDone }: ConfirmChangeDialogProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'domain/identity', 'common']);
  const queryClient = useQueryClient();
  const queryKey = twoFactorQueryKeys.confirmation();
  const [isChoosing, setIsChoosing] = useState(false);
  const [usingRecoveryCode, setUsingRecoveryCode] = useState(false);

  // Opening again resumes the session's pending confirmation, so the POST is safe to run as a query.
  const confirmation = useQuery({
    gcTime: 0,
    queryFn: () => startConfirmation(null, false),
    queryKey,
    retry: false,
    staleTime: Infinity,
  });
  const switchMethod = useMutation({
    mutationFn: ({ method, resend }: { method: TwoFactorMethod; resend: boolean }) => startConfirmation(method, resend),
    onSuccess: (started) => {
      queryClient.setQueryData(queryKey, started);
      setUsingRecoveryCode(false);
      setIsChoosing(false);
    },
  });
  const submit = useMutation({
    mutationFn: async (code: AccountChangeCode) =>
      change.kind === 'disable' ? disableMethod(change.method, code).then(() => []) : replaceRecoveryCodes(code),
    onSuccess: async (recoveryCodes) => {
      await queryClient.invalidateQueries({ queryKey: twoFactorQueryKeys.status() });
      onDone(recoveryCodes);
    },
  });

  const choose = (option: VerifyOption) => {
    if (option === 'recovery_code') {
      setUsingRecoveryCode(true);
      setIsChoosing(false);
      submit.reset();
      return;
    }

    submit.reset();
    switchMethod.mutate({ method: option, resend: false });
  };

  const data = confirmation.data;
  const options = data ? otherOptions(data, usingRecoveryCode) : [];
  const instruction = data ? promptInstruction(data.prompt) : null;
  const lead =
    change.kind === 'disable'
      ? t('confirm.disable', { method: t(`domain/identity:twoFactorMethods.${change.method}.label`) })
      : t('confirm.replaceCodes');
  const methodInstruction =
    data && instruction
      ? t(instruction.key, {
          destination: instruction.destination,
          source: t(`domain/identity:twoFactorMethods.${data.activeMethod}.source`),
        })
      : '';
  const resendAvailableAt = !usingRecoveryCode ? (data?.resendAvailableAt ?? null) : null;

  return (
    <Dialog closeLabel={t('common:actions.close')} onClose={onClose} open title={t('confirm.heading')}>
      <div className="grid gap-4">
        <p>{lead}</p>
        {confirmation.isPending && <StatusNotice>{t('confirm.loading')}</StatusNotice>}
        {confirmation.isError && <StatusNotice tone="error">{t(settingsErrorKey(confirmation.error))}</StatusNotice>}
        {data && isChoosing && (
          <MethodChoice
            disabled={switchMethod.isPending}
            onBack={() => setIsChoosing(false)}
            onChoose={choose}
            options={options}
          />
        )}
        {data && !isChoosing && (
          <CodeEntry
            error={submit.error ?? switchMethod.error}
            instruction={usingRecoveryCode ? t('prompts.recoveryCode') : methodInstruction}
            isPending={submit.isPending}
            isRecoveryCode={usingRecoveryCode}
            onCancel={onClose}
            onSubmit={(code) => submit.mutate({ code, isRecoveryCode: usingRecoveryCode })}
            pendingLabel={t('confirm.submitting')}
            resend={
              resendAvailableAt === null
                ? undefined
                : {
                    availableAt: resendAvailableAt,
                    isPending: switchMethod.isPending,
                    onResend: () => switchMethod.mutate({ method: data.activeMethod, resend: true }),
                  }
            }
            submitLabel={t('confirm.submit')}
          >
            {options.length > 0 && (
              <button
                className="cursor-pointer justify-self-start text-sm text-muted hover:text-ink"
                onClick={() => setIsChoosing(true)}
                type="button"
              >
                {t('differentMethod')}
              </button>
            )}
          </CodeEntry>
        )}
      </div>
    </Dialog>
  );
}
