import { useTranslation } from 'react-i18next';

import type { TwoFactorMethod } from '@/domain/identity';

export type VerifyOption = TwoFactorMethod | 'recovery_code';

interface MethodChoiceProps {
  disabled: boolean;
  onBack: () => void;
  onChoose: (option: VerifyOption) => void;
  options: VerifyOption[];
}

/** "Use a different method": the user's other methods and, while they have some, a recovery code. */
export function MethodChoice({ disabled, onBack, onChoose, options }: MethodChoiceProps) {
  const { t } = useTranslation(['features/manage-two-factor', 'domain/identity']);

  return (
    <div className="grid gap-4">
      <h3 className="text-lg">{t('chooseHeading')}</h3>
      <ul className="grid overflow-hidden rounded-2xl border border-line">
        {options.map((option) => (
          <li className="border-line not-first:border-t" key={option}>
            <button
              className="flex w-full cursor-pointer items-center justify-between px-4 py-3 text-left hover:bg-surface-raised disabled:cursor-wait"
              disabled={disabled}
              onClick={() => onChoose(option)}
              type="button"
            >
              {option === 'recovery_code' ? t('recoveryCode') : t(`domain/identity:twoFactorMethods.${option}.label`)}
              <span aria-hidden className="text-muted">
                ›
              </span>
            </button>
          </li>
        ))}
      </ul>
      <button
        className="cursor-pointer justify-self-start text-sm text-muted hover:text-ink"
        onClick={onBack}
        type="button"
      >
        {t('back')}
      </button>
    </div>
  );
}
