import { StatusNotice } from '@vaultly/ui';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';

import { loadTurnstile, type Turnstile } from '../lib/turnstile';

interface TurnstileWidgetProps {
  /** Receives the token of a solved check, or `null` once it expired, failed or was reset. */
  onToken: (token: string | null) => void;
  /** Changing it asks for a new check; tokens work only once. */
  resetSignal: number;
  siteKey: string;
}

/** Cloudflare Turnstile: tells people from bots, usually without asking them anything. */
export function TurnstileWidget({ onToken, resetSignal, siteKey }: TurnstileWidgetProps) {
  const { i18n, t } = useTranslation('features/register-with-password');
  const containerRef = useRef<HTMLDivElement>(null);
  const widgetRef = useRef<{ id: string; turnstile: Turnstile } | null>(null);
  const onTokenRef = useRef(onToken);
  const [loadFailed, setLoadFailed] = useState(false);

  useEffect(() => {
    onTokenRef.current = onToken;
  });

  useEffect(() => {
    let active = true;
    loadTurnstile().then(
      (turnstile) => {
        if (!active || !containerRef.current) {
          return;
        }
        const clearToken = () => onTokenRef.current(null);
        const id = turnstile.render(containerRef.current, {
          callback: (token) => onTokenRef.current(token),
          'error-callback': clearToken,
          'expired-callback': clearToken,
          language: i18n.language,
          sitekey: siteKey,
          theme: 'auto',
        });
        widgetRef.current = { id, turnstile };
      },
      () => {
        if (active) {
          setLoadFailed(true);
        }
      },
    );
    return () => {
      active = false;
      const widget = widgetRef.current;
      widgetRef.current = null;
      widget?.turnstile.remove(widget.id);
    };
  }, [i18n.language, siteKey]);

  useEffect(() => {
    if (resetSignal === 0) {
      return;
    }
    const widget = widgetRef.current;
    widget?.turnstile.reset(widget.id);
    onTokenRef.current(null);
  }, [resetSignal]);

  return (
    <div className="grid gap-2">
      <div className="min-h-16.5" ref={containerRef} />
      {loadFailed && <StatusNotice tone="error">{t('captcha.loadFailed')}</StatusNotice>}
    </div>
  );
}
