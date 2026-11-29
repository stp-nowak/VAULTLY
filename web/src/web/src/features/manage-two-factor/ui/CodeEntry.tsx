import { Button, StatusNotice, TextField } from '@vaultly/ui';
import { useTranslation } from 'react-i18next';

import { formatCountdown, useSecondsUntil } from '../lib/useSecondsUntil';
import { settingsErrorKey } from '../model/settingsErrorKey';

export interface CodeEntryProps {
  /** Shown under the field, e.g. "Use a different method". */
  children?: React.ReactNode;
  error: unknown;
  instruction: string;
  isPending: boolean;
  /** Recovery codes hold letters; method codes only digits. */
  isRecoveryCode?: boolean;
  onCancel: () => void;
  onSubmit: (code: string) => void;
  pendingLabel: string;
  /** Sends a new code; only for methods that send one. */
  resend?: { availableAt: Date; isPending: boolean; onResend: () => void };
  submitLabel: string;
}

/** The code field of a two-step verification dialog, with a resend countdown for sent codes. */
export function CodeEntry({
  children,
  error,
  instruction,
  isPending,
  isRecoveryCode = false,
  onCancel,
  onSubmit,
  pendingLabel,
  resend,
  submitLabel,
}: CodeEntryProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'common']);
  const secondsLeft = useSecondsUntil(resend?.availableAt ?? null);

  return (
    <form
      className="grid gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        onSubmit(String(new FormData(event.currentTarget).get('code') ?? ''));
      }}
    >
      <p className="text-muted">{instruction}</p>
      <TextField
        autoComplete="one-time-code"
        autoFocus
        inputMode={isRecoveryCode ? 'text' : 'numeric'}
        key={isRecoveryCode ? 'recovery' : 'method'}
        label={t('codeLabel')}
        maxLength={isRecoveryCode ? 20 : 10}
        name="code"
        required
        spellCheck={false}
      />
      {resend !== undefined && (
        <p className="-mt-2 text-sm">
          {secondsLeft > 0 && (
            <span className="text-muted">{t('resendIn', { time: formatCountdown(secondsLeft) })}</span>
          )}
          {secondsLeft === 0 && (
            <button
              className="cursor-pointer border-b border-line-strong pb-0.5 text-ink hover:border-accent disabled:cursor-wait"
              disabled={resend.isPending}
              onClick={resend.onResend}
              type="button"
            >
              {t('resend')}
            </button>
          )}
        </p>
      )}
      {error !== null && error !== undefined && <StatusNotice tone="error">{t(settingsErrorKey(error))}</StatusNotice>}
      {children}
      <div className="flex flex-wrap justify-end gap-3">
        <Button disabled={isPending} onClick={onCancel} variant="ghost">
          {t('common:actions.cancel')}
        </Button>
        <Button disabled={isPending} type="submit">
          {isPending ? pendingLabel : submitLabel}
        </Button>
      </div>
    </form>
  );
}
