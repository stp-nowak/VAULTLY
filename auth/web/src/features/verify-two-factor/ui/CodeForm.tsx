import { useMutation } from '@tanstack/react-query';

import { Button, StatusNotice, Switch, TextField } from '@vaultly/ui';
import { useId, useState } from 'react';
import { useTranslation } from 'react-i18next';

import type { TwoFactorCode } from '@/domain/authorization-request';
import { navigateToUrl } from '@/shared/lib';

import { formatCountdown, useSecondsUntil } from '../lib/useSecondsUntil';
import { twoFactorErrorKey } from '../model/twoFactorError';

export interface CodeFormProps {
  /** What the user is asked to do, e.g. "We sent a code to a***@example.com." */
  instruction: string;
  /** Recovery codes hold letters; method codes only digits. */
  kind: 'method' | 'recovery';
  /** A failed resend or method switch, shown like a refused code. */
  otherError: unknown;
  /** Sends a new code; omitted for codes nothing sends. */
  resend?: { availableAt: Date | null; isPending: boolean; onResend: () => void };
  /** Checks the code; resolves to where the browser goes next. */
  submit: (code: TwoFactorCode) => Promise<string>;
}

/** The code field of a two-factor step, with "trust this device" and, for sent codes, a resend countdown. */
export function CodeForm({ instruction, kind, otherError, resend, submit }: CodeFormProps) {
  const { t } = useTranslation(['features/verify-two-factor', 'domain/authorization-request', 'common']);
  const trustLabelId = useId();
  const [trustDevice, setTrustDevice] = useState(false);
  const mutation = useMutation({ mutationFn: submit, onSuccess: (redirectUrl) => navigateToUrl(redirectUrl) });
  const isBusy = mutation.isPending || mutation.isSuccess;
  const secondsLeft = useSecondsUntil(resend?.availableAt ?? null);
  const error = mutation.error ?? otherError;

  return (
    <form
      aria-label={t('formLabel')}
      className="grid gap-4"
      onSubmit={(event) => {
        event.preventDefault();
        const form = new FormData(event.currentTarget);
        mutation.mutate({ code: String(form.get('code') ?? ''), trustDevice });
      }}
    >
      <p className="text-muted">{instruction}</p>
      <TextField
        autoComplete="one-time-code"
        autoFocus
        inputMode={kind === 'method' ? 'numeric' : 'text'}
        label={t('codeLabel')}
        maxLength={kind === 'method' ? 10 : 20}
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
      <div className="flex items-center gap-3">
        <Switch aria-labelledby={trustLabelId} checked={trustDevice} onCheckedChange={setTrustDevice} />
        <span className="text-sm" id={trustLabelId}>
          {t('trustDevice')}
        </span>
      </div>
      {error !== null && error !== undefined && <StatusNotice tone="error">{t(twoFactorErrorKey(error))}</StatusNotice>}
      <Button disabled={isBusy} type="submit">
        {isBusy ? t('verifying') : t('verify')}
      </Button>
    </form>
  );
}
