import type { TwoFactorMethod, TwoFactorStatus } from '@/domain/identity';

export interface MethodRow {
  isDefault: boolean;
  isOn: boolean;
  method: TwoFactorMethod;
}

/** One row per method the service offers, in its order. */
export function methodRows(status: TwoFactorStatus): MethodRow[] {
  return status.availableMethods.map((method) => ({
    isDefault: status.defaultMethod === method,
    isOn: status.enabledMethods.includes(method),
    method,
  }));
}

/** Recovery codes are shown while the user has some or one of their methods gives them. */
export function showsRecoveryCodes(status: TwoFactorStatus): boolean {
  return status.enabledMethods.length > 0 && (status.recoveryCodesLeft > 0 || status.canReplaceRecoveryCodes);
}
