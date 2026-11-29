import { useEffect, useState } from 'react';

/** Whole seconds until `moment`, counting down once a second; 0 once it has passed or without one. */
export function useSecondsUntil(moment: Date | null): number {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    if (!moment) {
      return;
    }

    const timer = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(timer);
  }, [moment]);

  return moment ? Math.max(0, Math.ceil((moment.getTime() - now) / 1000)) : 0;
}

/** `m:ss`, e.g. `0:42`. */
export function formatCountdown(seconds: number): string {
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
}
