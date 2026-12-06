import { createContext, useContext } from 'react';
import { HttpHelpAuthService, type IHelpAuthService } from '../auth/helpAuthService';
import { helpRuntimeConfig, type HelpRuntimeConfig } from '../config/runtimeConfig';
import { MarkdownContentService, type IContentService } from '../content/contentService';
import {
  HttpApplicationRegistryClient,
  ProjectRegistryService,
  type IProjectRegistryService,
} from '../registry/projectRegistryService';
import { HelpSearchService, type ISearchService } from '../search/searchService';

export interface HelpServiceContainer {
  readonly config: HelpRuntimeConfig;
  readonly auth: IHelpAuthService;
  readonly registry: IProjectRegistryService;
  readonly content: IContentService;
  readonly search: ISearchService;
}

export function createHelpServiceContainer(overrides?: Partial<HelpServiceContainer>): HelpServiceContainer {
  const config = overrides?.config ?? helpRuntimeConfig;
  const auth = overrides?.auth ?? new HttpHelpAuthService(config.appServiceUrl);
  const registry = overrides?.registry ?? new ProjectRegistryService(
    undefined,
    new HttpApplicationRegistryClient(config.appServiceUrl),
  );
  const content = overrides?.content ?? new MarkdownContentService();
  const search = overrides?.search ?? new HelpSearchService(registry, content);
  return { config, auth, registry, content, search };
}

export const defaultHelpContainer = createHelpServiceContainer();

export const HelpServicesContext = createContext<HelpServiceContainer>(defaultHelpContainer);

export function useHelpServices(): HelpServiceContainer {
  return useContext(HelpServicesContext);
}
