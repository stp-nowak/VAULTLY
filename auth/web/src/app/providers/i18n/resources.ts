import type { Resource } from 'i18next';

import { authorizationRequestTranslations } from '@/domain/authorization-request';
import { assignUserRoleTranslations } from '@/features/assign-user-role';
import { cancelPasswordResetTranslations } from '@/features/cancel-password-reset';
import { completeRegistrationTranslations } from '@/features/complete-registration';
import { startRegistrationTranslations } from '@/features/start-registration';
import { requestPasswordResetTranslations } from '@/features/request-password-reset';
import { resetPasswordTranslations } from '@/features/reset-password';
import { signInWithPasswordTranslations } from '@/features/sign-in-with-password';
import { signInWithProviderTranslations } from '@/features/sign-in-with-provider';
import { signOutTranslations } from '@/features/sign-out';
import { switchLanguageTranslations } from '@/features/switch-language';
import { toggleSignInMethodTranslations } from '@/features/toggle-sign-in-method';
import { verifyTwoFactorTranslations } from '@/features/verify-two-factor';
import { adminConsoleTranslations } from '@/pages/admin-console';
import { adminSignInMethodsTranslations } from '@/pages/admin-sign-in-methods';
import { adminUsersTranslations } from '@/pages/admin-users';
import { cancelPasswordResetPageTranslations } from '@/pages/cancel-password-reset';
import { completeRegistrationPageTranslations } from '@/pages/complete-registration';
import { forgotPasswordTranslations } from '@/pages/forgot-password';
import { homeTranslations } from '@/pages/home';
import { loggedOutTranslations } from '@/pages/logged-out';
import { loginTranslations } from '@/pages/login';
import { registerTranslations } from '@/pages/register';
import { resetPasswordPageTranslations } from '@/pages/reset-password';
import { routeErrorTranslations } from '@/pages/route-error';
import { signInErrorTranslations } from '@/pages/sign-in-error';
import { twoFactorTranslations } from '@/pages/two-factor';
import { commonTranslations, supportedLanguages, type Language } from '@/shared/i18n';
import { consoleShellTranslations } from '@/widgets/console-shell';

import { appTranslations } from './appTranslations';

/** Every namespace of the SPA in every language: `app`, `common` and one per slice, named after the slice's path. */
export const namespaces = {
  app: appTranslations,
  common: commonTranslations,
  'domain/authorization-request': authorizationRequestTranslations,
  'features/assign-user-role': assignUserRoleTranslations,
  'features/cancel-password-reset': cancelPasswordResetTranslations,
  'features/complete-registration': completeRegistrationTranslations,
  'features/request-password-reset': requestPasswordResetTranslations,
  'features/reset-password': resetPasswordTranslations,
  'features/sign-in-with-password': signInWithPasswordTranslations,
  'features/sign-in-with-provider': signInWithProviderTranslations,
  'features/sign-out': signOutTranslations,
  'features/start-registration': startRegistrationTranslations,
  'features/switch-language': switchLanguageTranslations,
  'features/toggle-sign-in-method': toggleSignInMethodTranslations,
  'features/verify-two-factor': verifyTwoFactorTranslations,
  'pages/admin-console': adminConsoleTranslations,
  'pages/admin-sign-in-methods': adminSignInMethodsTranslations,
  'pages/admin-users': adminUsersTranslations,
  'pages/cancel-password-reset': cancelPasswordResetPageTranslations,
  'pages/complete-registration': completeRegistrationPageTranslations,
  'pages/forgot-password': forgotPasswordTranslations,
  'pages/home': homeTranslations,
  'pages/logged-out': loggedOutTranslations,
  'pages/login': loginTranslations,
  'pages/register': registerTranslations,
  'pages/reset-password': resetPasswordPageTranslations,
  'pages/route-error': routeErrorTranslations,
  'pages/sign-in-error': signInErrorTranslations,
  'pages/two-factor': twoFactorTranslations,
  'widgets/console-shell': consoleShellTranslations,
} as const;

function namespacesIn(language: Language) {
  return Object.fromEntries(Object.entries(namespaces).map(([namespace, texts]) => [namespace, texts[language]]));
}

export const resources: Resource = Object.fromEntries(
  supportedLanguages.map((language) => [language, namespacesIn(language)]),
);
