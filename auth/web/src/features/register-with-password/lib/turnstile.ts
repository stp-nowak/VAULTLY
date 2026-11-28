/** The part of Cloudflare Turnstile's browser API the registration form uses (explicit rendering). */
export interface Turnstile {
  remove(widgetId: string): void;
  render(container: HTMLElement, options: TurnstileOptions): string;
  reset(widgetId: string): void;
}

export interface TurnstileOptions {
  callback: (token: string) => void;
  'error-callback': () => void;
  'expired-callback': () => void;
  language: string;
  sitekey: string;
  theme: 'auto';
}

declare global {
  interface Window {
    turnstile?: Turnstile;
  }
}

const scriptUrl = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';

let loading: Promise<Turnstile> | undefined;

/** Loads Cloudflare's script once per page; a failed load may be retried. */
export function loadTurnstile(): Promise<Turnstile> {
  if (window.turnstile) {
    return Promise.resolve(window.turnstile);
  }

  loading ??= new Promise<Turnstile>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = scriptUrl;
    script.onload = () => {
      if (window.turnstile) {
        resolve(window.turnstile);
      } else {
        reject(new Error('Turnstile did not load.'));
      }
    };
    script.onerror = () => {
      loading = undefined;
      script.remove();
      reject(new Error('Turnstile did not load.'));
    };
    document.head.append(script);
  });
  return loading;
}
