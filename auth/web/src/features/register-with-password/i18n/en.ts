export const en = {
  captcha: {
    loadFailed: "We couldn't load the check that you're human. Reload the page to try again.",
  },
  creating: 'Creating your account…',
  errors: {
    captchaFailed: "We couldn't confirm you're human. Please try again.",
    emailTaken: 'An account with this email already exists. Sign in instead.',
    invalidInput: 'Check your name and email address.',
    methodDisabled: 'Creating an account with a password is switched off.',
    unknown: "We couldn't create your account. Please try again.",
    weakPassword: 'Use {{min}} to 128 characters for your password.',
  },
  formLabel: 'Create an account',
  passwordHint: 'At least {{min}} characters.',
  submit: 'Create account',
} as const;
