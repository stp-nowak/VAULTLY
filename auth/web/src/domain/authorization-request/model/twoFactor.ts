/** A second sign-in step a user can turn on. Every method needs its texts under `twoFactorMethods` in `i18n/en.ts`. */
export type TwoFactorMethod = 'authenticator' | 'email';

export const twoFactorMethods: readonly TwoFactorMethod[] = ['authenticator', 'email'];

/** What a two-factor step asks of the user. Screens render by kind, never by method. */
export type TwoFactorPrompt = { destination: string; kind: 'code_sent' } | { kind: 'enter_generated_code' };

/** The two-factor step of a sign-in, as `POST /api/authorization-requests/{id}/two-factor` returns it. */
export interface TwoFactorChallenge {
  activeMethod: TwoFactorMethod;
  defaultMethod: TwoFactorMethod;
  /** The user's methods, for "use a different method". */
  methods: TwoFactorMethod[];
  prompt: TwoFactorPrompt;
  /** Whether the user has unused recovery codes. */
  recoveryCodes: boolean;
  /** When a new code may be sent for the active method; `null` when it sends none. */
  resendAvailableAt: Date | null;
}

/** Opening the two-factor page either shows the challenge or, on a trusted browser, finishes the sign-in. */
export type OpenedTwoFactorChallenge =
  { challenge: TwoFactorChallenge; kind: 'challenge' } | { kind: 'redirect'; url: string };

/** Where a password sign-in goes next: on to the app, or to the two-factor page. */
export type SignInOutcome = { kind: 'redirect'; url: string } | { kind: 'two_factor' };
