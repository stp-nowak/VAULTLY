import { useMutation, useQueryClient } from '@tanstack/react-query';

import { useState } from 'react';
import { useTranslation } from 'react-i18next';

import {
  redeemRecoveryCode,
  startTwoFactorStep,
  twoFactorChallengeQueryOptions,
  verifyTwoFactorCode,
  type OpenedTwoFactorChallenge,
  type TwoFactorChallenge,
  type TwoFactorMethod,
} from '@/domain/authorization-request';

import { CodeForm } from './CodeForm';
import { MethodChoice, type TwoFactorOption } from './MethodChoice';

interface TwoFactorStepProps {
  challenge: TwoFactorChallenge;
  requestId: string;
}

type View = { choosing: boolean; code: 'method' | 'recovery' };

/**
 * The second sign-in step: a code of the active method (the user's default first), "use a different method" when
 * there is anything to switch to, and recovery codes. Screens follow the prompt's kind, never the method.
 */
export function TwoFactorStep({ challenge, requestId }: TwoFactorStepProps) {
  const { t } = useTranslation(['features/verify-two-factor', 'domain/authorization-request']);
  const queryClient = useQueryClient();
  const [view, setView] = useState<View>({ choosing: false, code: 'method' });

  const step = useMutation({
    mutationFn: ({ method, resend }: { method: TwoFactorMethod; resend: boolean }) =>
      startTwoFactorStep(requestId, method, resend),
    onSuccess: (next) => {
      const opened: OpenedTwoFactorChallenge = { challenge: next, kind: 'challenge' };
      queryClient.setQueryData(twoFactorChallengeQueryOptions(requestId).queryKey, opened);
      setView({ choosing: false, code: 'method' });
    },
  });

  const options: TwoFactorOption[] = [
    ...challenge.methods.filter((method) => view.code === 'recovery' || method !== challenge.activeMethod),
    ...(challenge.recoveryCodes && view.code === 'method' ? (['recovery_code'] as const) : []),
  ];

  const choose = (option: TwoFactorOption) => {
    if (option === 'recovery_code') {
      setView({ choosing: false, code: 'recovery' });
    } else if (option === challenge.activeMethod) {
      setView({ choosing: false, code: 'method' });
    } else {
      step.mutate({ method: option, resend: false });
    }
  };

  const instructions: Record<TwoFactorChallenge['prompt']['kind'], string> = {
    code_sent: t('prompts.codeSent', {
      destination: challenge.prompt.kind === 'code_sent' ? challenge.prompt.destination : '',
    }),
    enter_generated_code: t('prompts.enterGeneratedCode', {
      source: t(`domain/authorization-request:twoFactorMethods.${challenge.activeMethod}.source`),
    }),
  };
  const isRecovery = view.code === 'recovery';

  return (
    <div className="grid gap-4">
      {view.choosing && (
        <MethodChoice
          disabled={step.isPending}
          onBack={() => setView({ ...view, choosing: false })}
          onChoose={choose}
          options={options}
        />
      )}
      {!view.choosing && (
        <>
          <CodeForm
            instruction={isRecovery ? t('prompts.recoveryCode') : instructions[challenge.prompt.kind]}
            key={isRecovery ? 'recovery' : challenge.activeMethod}
            kind={isRecovery ? 'recovery' : 'method'}
            otherError={step.error}
            resend={
              !isRecovery && challenge.resendAvailableAt !== null
                ? {
                    availableAt: challenge.resendAvailableAt,
                    isPending: step.isPending,
                    onResend: () => step.mutate({ method: challenge.activeMethod, resend: true }),
                  }
                : undefined
            }
            submit={(code) => (isRecovery ? redeemRecoveryCode(requestId, code) : verifyTwoFactorCode(requestId, code))}
          />
          {options.length > 0 && (
            <button
              className="cursor-pointer justify-self-center border-b border-line-strong pb-0.5 text-sm text-ink hover:border-accent"
              onClick={() => setView({ ...view, choosing: true })}
              type="button"
            >
              {t('differentMethod')}
            </button>
          )}
        </>
      )}
    </div>
  );
}
