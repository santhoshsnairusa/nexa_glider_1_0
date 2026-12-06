// Runtime browser-safe configuration. Populated by container startup (40-runtime-config.sh)
// or replaced per environment without rebuilding the deployment artifact.
// Never place secrets, credentials, or private keys in this file.
window.__NEXA_RUNTIME_CONFIG__ = {
  authServiceUrl: "",
  appServiceUrl: "",
  authApplicationCode: "NEX-IDENTITY",
  hubUrl: "",
  authUrl: "",
  appManagerUrl: "",
  helpUrl: "",
};

window.__NEXA_PRODUCT_CONFIG__ = {
  RUNTIME_ENV: "",
  APP_BASE_URL: "",
  APP_BASE_PATH: "",
  PUBLIC_API_BASE_URL: "",
  ASSET_BASE_URL: "",
  AUTH_BASE_URL: "",
  HELP_BASE_URL: "",
};
