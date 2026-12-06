import { expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { ThemeProvider, createTheme } from '@mui/material';
import { LoginPage } from './LoginPage';

it('renders the centralized identity login form', () => {
  render(
    <ThemeProvider theme={createTheme()}>
      <MemoryRouter>
        <LoginPage />
      </MemoryRouter>
    </ThemeProvider>,
  );

  expect(screen.getByText('Apps Manager')).toBeInTheDocument();
  expect(screen.getByRole('textbox', { name: /Email address/i })).toBeInTheDocument();
  expect(document.querySelector('input[type="password"]')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
});
