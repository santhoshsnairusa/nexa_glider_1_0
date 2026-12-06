import { runtimeConfig } from './runtimeConfig';
import { validateRuntimeConfig } from './validateRuntimeConfig';

export const runtimeConfigurationErrors = validateRuntimeConfig(runtimeConfig);
