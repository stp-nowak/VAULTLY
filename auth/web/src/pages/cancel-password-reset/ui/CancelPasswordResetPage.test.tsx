import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';

import { renderRoute, server } from '@/shared/test';

import { CancelPasswordResetPage } from './CancelPasswordResetPage';

function renderCancel(url: string) {
  return renderRoute({ component: CancelPasswordResetPage, initialEntry: url, path: '/cancel-password-reset' });
}

describe('CancelPasswordResetPage', () => {
  it('cancels the link only when asked to, never just by opening the page', async () => {
    const sent: unknown[] = [];
    server.use(
      http.post('*/api/password-reset/cancellation', async ({ request }) => {
        sent.push(await request.json());
        return new HttpResponse(null, { status: 204 });
      }),
    );
    await renderCancel('/cancel-password-reset?token=abc');

    expect(screen.getByRole('heading', { name: "Didn't ask to reset your password?" })).toBeInTheDocument();
    expect(sent).toEqual([]);

    await userEvent.click(screen.getByRole('button', { name: 'Cancel the link' }));

    expect(await screen.findByRole('status')).toHaveTextContent(
      "The link was cancelled. Your password hasn't changed.",
    );
    expect(sent).toEqual([{ token: 'abc' }]);
  });

  it('says when cancelling failed', async () => {
    server.use(http.post('*/api/password-reset/cancellation', () => new HttpResponse(null, { status: 500 })));
    await renderCancel('/cancel-password-reset?token=abc');

    await userEvent.click(screen.getByRole('button', { name: 'Cancel the link' }));

    expect(await screen.findByRole('alert')).toHaveTextContent("We couldn't cancel the link. Please try again.");
  });

  it('says the link is not valid when it has no token, without calling the API', async () => {
    const onRequest = vi.fn();
    server.events.on('request:start', onRequest);
    await renderCancel('/cancel-password-reset');

    expect(screen.getByRole('alert')).toHaveTextContent("This link is not valid. Your password hasn't changed.");
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
    expect(onRequest).not.toHaveBeenCalled();
    server.events.removeListener('request:start', onRequest);
  });
});
