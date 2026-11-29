// Public API of the identity domain slice. Mirrors the Identity bounded context (auth/), reached via the web API.
// Other layers import only from here, never from internal segments.
export { buildLoginUrl } from './api/identityApi';
export { identityQueryKeys, sessionsQueryOptions } from './api/identityQueries';
export {
  twoFactorQueryKeys,
  twoFactorRoutes,
  twoFactorSettingsErrorOf,
  twoFactorStatusQueryOptions,
} from './api/twoFactorApi';
export { parseRecoveryCodes, parseTwoFactorConfirmation, parseTwoFactorSetup } from './api/twoFactorParsers';
export { useAuth } from './model/authContext';
export type { AuthContextValue, AuthState, AuthStatus } from './model/authContext';
export { AuthProvider } from './model/AuthProvider';
export type { AuthSession, AuthUser, CurrentUser } from './model/types';
export { twoFactorMethods } from './model/twoFactor';
export type {
  TwoFactorConfirmation,
  TwoFactorMethod,
  TwoFactorPrompt,
  TwoFactorSettingsError,
  TwoFactorSetup,
  TwoFactorStatus,
} from './model/twoFactor';
export { SessionSummary } from './ui/SessionSummary';
export { translations as identityTranslations } from './i18n';
