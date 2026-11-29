// Public API of the authorization-request domain slice. Mirrors the AuthorizationRequest aggregate of the Identity
// bounded context (auth/src). Other layers import only from here, never from internal segments.
export { authorizationRequestRoutes, getAuthorizationRequest } from './api/authorizationRequestApi';
export { authorizationRequestQueryKeys, authorizationRequestQueryOptions } from './api/authorizationRequestQueries';
export { parseSignInResponse } from './api/parsers';
export {
  redeemRecoveryCode,
  startTwoFactorStep,
  twoFactorChallengeQueryOptions,
  twoFactorQueryKeys,
  verifyTwoFactorCode,
} from './api/twoFactorApi';
export type { TwoFactorCode } from './api/twoFactorApi';
export { parseSignInOutcome } from './api/twoFactorParsers';
export { signInFailureOf } from './lib/signInFailure';
export type { SignInFailure } from './lib/signInFailure';
export { resolveSignInState } from './model/signInState';
export type { SignInNotice, SignInState } from './model/signInState';
export type { AuthorizationRequest, AuthorizationRequestStatus, IdentityProvider } from './model/types';
export { twoFactorMethods } from './model/twoFactor';
export type {
  OpenedTwoFactorChallenge,
  SignInOutcome,
  TwoFactorChallenge,
  TwoFactorMethod,
  TwoFactorPrompt,
} from './model/twoFactor';
export { translations as authorizationRequestTranslations } from './i18n';
