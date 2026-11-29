import type { TwoFactorMethod, TwoFactorStatus } from '@/domain/identity';

export interface MethodRow {
  /** Whether the user's recovery codes back up this method, so its row shows them. */
  hasRecoveryCodes: boolean;
  isDefault: boolean;
  isOn: boolean;
  method: TwoFactorMethod;
}

/** One row per method the service offers, in its order. */
export function methodRows(status: TwoFactorStatus): MethodRow[] {
  return status.availableMethods.map((method) => {
    const isOn = status.enabledMethods.includes(method);
    return {
      hasRecoveryCodes: isOn && status.recoveryCodesMethod === method,
      isDefault: status.defaultMethod === method,
      isOn,
      method,
    };
  });
}
