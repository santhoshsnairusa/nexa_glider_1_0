import type { RuntimeConfig } from './runtimeConfig';

export function validateRuntimeConfig(config: RuntimeConfig): string[] {
  const errors: string[] = [];
  const validateUrl = (name: string, value: string) => {
    if (!value) errors.push(`${name} is required`);
    else {
      if (value.startsWith('/')) {
        if (!value.startsWith('/') || value.length === 1) errors.push(`${name} is not a valid URL`);
        return;
      }
      try {
        const url = new URL(value);
        if (url.protocol !== 'http:' && url.protocol !== 'https:') errors.push(`${name} must use HTTP or HTTPS`);
      } catch {
        errors.push(`${name} is not a valid URL`);
      }
    }
  };

  validateUrl('Auth service URL', config.authServiceUrl);
  validateUrl('App service URL', config.appServiceUrl);
  validateUrl('Nexa hub URL', config.hubUrl);
  validateUrl('Nexa auth URL', config.authUrl);
  validateUrl('Nexa app manager URL', config.appManagerUrl);
  validateUrl('Nexa help URL', config.helpUrl);
  if (!config.authApplicationCode) errors.push('Auth application code is required');
  return errors;
}
