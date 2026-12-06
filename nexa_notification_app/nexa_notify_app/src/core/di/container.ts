import { loadNotifyRuntimeSettings } from '../config/notifyConfig';
import { InMemoryTokenStore } from '../auth/tokenStore';
import { HttpNotifyApiService, type INotifyApiService } from '../http/notifyApiClient';

export interface NotifyContainer {
  settings: ReturnType<typeof loadNotifyRuntimeSettings>;
  tokens: InMemoryTokenStore;
  api: INotifyApiService;
}

const settings = loadNotifyRuntimeSettings();
const tokens = new InMemoryTokenStore();
const api = new HttpNotifyApiService(settings.resolver, tokens);

export const notifyContainer: NotifyContainer = {
  settings,
  tokens,
  api,
};
