import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { HomePage } from './HomePage';

describe('HomePage', () => {
  it('says where signing in starts without claiming the user is signed out', () => {
    render(<HomePage />);

    expect(screen.getByRole('heading', { name: 'Vaultly sign-in' })).toBeInTheDocument();
    expect(screen.getByText('Open the app you want to use and sign in from there.')).toBeInTheDocument();
    expect(screen.queryByText(/signed out/i)).not.toBeInTheDocument();
  });
});
