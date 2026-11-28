import { useEffect, useState } from 'react';

/**
 * Removes a search parameter from the address bar without navigating, so a one-time secret such as a reset token
 * does not stay in the history or get sent as a referrer.
 */
export function hideSearchParam(name: string): void {
  const url = new URL(window.location.href);
  if (!url.searchParams.has(name)) {
    return;
  }

  url.searchParams.delete(name);
  window.history.replaceState(window.history.state, '', url);
}

/**
 * Returns a search parameter's value from the first render and hides it from the address bar. The value is kept in
 * state because the router re-reads the address bar when it mounts and would then drop the hidden parameter.
 */
export function useConsumedSearchParam(name: string, value: string | undefined): string | undefined {
  const [consumed] = useState(value);

  useEffect(() => hideSearchParam(name), [name]);

  return consumed;
}
