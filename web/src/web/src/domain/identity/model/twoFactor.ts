/**
 * Two-step verification methods this app knows how to name. The Identity service may offer more; parsers drop the
 * ones missing here, so adding a method is one entry here plus its translations.
 */
export const twoFactorMethods = ['authenticator', 'email'] as const;

export type TwoFactorMethod = (typeof twoFactorMethods)[number];

/** What a step asks of the user; screens render by kind, never by method. */
export type TwoFactorPrompt =
  | { kind: 'code_sent'; destination: string }
  | { kind: 'enter_generated_code' }
  | { key: string; keyUri: string; kind: 'scan_qr_code' };

/** The user's two-step verification as Settings shows it (`GET /api/auth/two-factor`). */
export interface TwoFactorStatus {
  availableMethods: TwoFactorMethod[];
  defaultMethod: TwoFactorMethod | null;
  enabledMethods: TwoFactorMethod[];
  recoveryCodesLeft: number;
  /** The enabled method the recovery codes back up; `null` when none of the user's methods gives codes. */
  recoveryCodesMethod: TwoFactorMethod | null;
}

/** A method being turned on: what the setup asks for and when a new code may be sent (`null`: it sends none). */
export interface TwoFactorSetup {
  prompt: TwoFactorPrompt;
  resendAvailableAt: Date | null;
}

/** The step that confirms a change of the settings ("confirm it's you"). */
export interface TwoFactorConfirmation {
  activeMethod: TwoFactorMethod;
  methods: TwoFactorMethod[];
  prompt: TwoFactorPrompt;
  /** Whether the user has unused recovery codes to confirm with instead. */
  recoveryCodes: boolean;
  resendAvailableAt: Date | null;
}

/** Why the web API refused a settings call (`{ "error": … }`, HTTP 400). */
export type TwoFactorSettingsError =
  | 'expired'
  | 'invalid_code'
  | 'invalid_input'
  | 'method_already_enabled'
  | 'method_not_enabled'
  | 'resend_too_soon'
  | 'too_many_attempts';
