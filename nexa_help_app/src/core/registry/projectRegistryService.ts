import defaultRegistry from './helpRegistry.json';
import type {
  AuthorizedHelpRegistryResponse,
  HelpModuleDefinition,
  HelpProjectDefinition,
  HelpRegistryFile,
  QuickLinkDefinition,
  RemoteRegistryProjectDto,
} from './registryTypes';

export class UnauthorizedHelpError extends Error {
  constructor(message = 'Authentication required to access help documentation.') {
    super(message);
    this.name = 'UnauthorizedHelpError';
  }
}

export interface IRemoteApplicationRegistryClient {
  fetchAuthorizedRegistry(includeArchived: boolean, accessToken: string): Promise<AuthorizedHelpRegistryResponse>;
  authorizeProject?(projectCode: string, accessToken: string): Promise<boolean>;
}

export class HttpApplicationRegistryClient implements IRemoteApplicationRegistryClient {
  private readonly appServiceUrl: string;

  constructor(appServiceUrl: string) {
    this.appServiceUrl = appServiceUrl.trim().replace(/\/+$/, '');
  }

  async fetchAuthorizedRegistry(
    includeArchived: boolean,
    accessToken: string,
  ): Promise<AuthorizedHelpRegistryResponse> {
    if (!this.appServiceUrl || !accessToken) {
      throw new UnauthorizedHelpError();
    }

    const url = `${this.appServiceUrl}/api/v1/help/registry?includeArchived=${includeArchived ? 'true' : 'false'}`;
    const response = await fetch(url, {
      headers: {
        Accept: 'application/json',
        Authorization: `Bearer ${accessToken}`,
      },
    });

    if (response.status === 401) {
      throw new UnauthorizedHelpError();
    }

    if (!response.ok) {
      throw new Error(`Failed to load authorized help registry (${response.status}).`);
    }

    const payload = (await response.json()) as {
      data?: {
        projects?: RemoteRegistryProjectDto[];
        authorizedProjectCodes?: string[];
        isPlatformAdmin?: boolean;
      };
    };

    const data = payload?.data;
    return {
      projects: Array.isArray(data?.projects) ? data.projects : [],
      authorizedProjectCodes: Array.isArray(data?.authorizedProjectCodes) ? data.authorizedProjectCodes : [],
      isPlatformAdmin: Boolean(data?.isPlatformAdmin),
    };
  }

  async authorizeProject(projectCode: string, accessToken: string): Promise<boolean> {
    if (!this.appServiceUrl || !accessToken) {
      throw new UnauthorizedHelpError();
    }

    const url = `${this.appServiceUrl}/api/v1/help/projects/${encodeURIComponent(projectCode.trim())}/authorize`;
    const response = await fetch(url, {
      headers: {
        Accept: 'application/json',
        Authorization: `Bearer ${accessToken}`,
      },
    });

    if (response.status === 401) {
      throw new UnauthorizedHelpError();
    }
    if (response.status === 403) {
      return false;
    }
    return response.ok;
  }
}

export interface IProjectRegistryService {
  getProjects(options?: { includeArchived?: boolean }): HelpProjectDefinition[];
  getProject(projectCode: string, options?: { includeArchived?: boolean }): HelpProjectDefinition | undefined;
  getModule(projectCode: string, moduleCode: string, options?: { includeArchived?: boolean }): HelpModuleDefinition | undefined;
  getQuickLinks(): QuickLinkDefinition[];
  isAuthorizationLoaded(): boolean;
  isProjectAuthorized(projectCode: string): boolean;
  isKnownProject(projectCode: string): boolean;
  syncWithRemoteRegistry(includeArchived?: boolean, accessToken?: string): Promise<HelpProjectDefinition[]>;
  applyAuthorizedProjects(response: AuthorizedHelpRegistryResponse): void;
  clearAuthorization(): void;
  registerProject(project: HelpProjectDefinition): void;
  subscribe(listener: () => void): () => void;
}

export class ProjectRegistryService implements IProjectRegistryService {
  private readonly initialProjects = new Map<string, HelpProjectDefinition>();
  private readonly projects = new Map<string, HelpProjectDefinition>();
  private readonly quickLinks: QuickLinkDefinition[];
  private readonly remoteClient?: IRemoteApplicationRegistryClient;
  private readonly listeners = new Set<() => void>();
  private authorizedProjectCodes: Set<string> | null = null;

  constructor(
    initialRegistry: HelpRegistryFile = defaultRegistry as HelpRegistryFile,
    remoteClient?: IRemoteApplicationRegistryClient,
    initialAuthorizedCodes?: string[],
  ) {
    this.remoteClient = remoteClient;
    this.quickLinks = [...initialRegistry.quickLinks];
    for (const project of initialRegistry.projects) {
      const normalized: HelpProjectDefinition = {
        ...project,
        source: project.source ?? 'registry',
        modules: [...project.modules].sort((a, b) => a.order - b.order || a.name.localeCompare(b.name)),
      };
      this.initialProjects.set(normalizeCode(project.projectCode), normalized);
      this.projects.set(normalizeCode(project.projectCode), normalized);
    }

    if (initialAuthorizedCodes) {
      this.authorizedProjectCodes = new Set(initialAuthorizedCodes.map(normalizeCode));
    }
  }

  isAuthorizationLoaded(): boolean {
    return this.authorizedProjectCodes !== null || !this.remoteClient;
  }

  isProjectAuthorized(projectCode: string): boolean {
    const key = normalizeCode(projectCode);
    if (!key) return false;
    if (this.authorizedProjectCodes === null) {
      return !this.remoteClient;
    }
    return this.authorizedProjectCodes.has(key);
  }

  isKnownProject(projectCode: string): boolean {
    return this.projects.has(normalizeCode(projectCode));
  }

  getProjects(options?: { includeArchived?: boolean }): HelpProjectDefinition[] {
    const includeArchived = Boolean(options?.includeArchived);
    return Array.from(this.projects.values())
      .filter((project) => this.isProjectAuthorized(project.projectCode))
      .filter((project) => includeArchived || project.status !== 'ARCHIVED')
      .sort((left, right) => left.order - right.order || left.name.localeCompare(right.name));
  }

  getProject(projectCode: string, options?: { includeArchived?: boolean }): HelpProjectDefinition | undefined {
    const key = normalizeCode(projectCode);
    if (!this.isProjectAuthorized(key)) {
      return undefined;
    }
    const project = this.projects.get(key);
    if (!project) return undefined;
    if (!options?.includeArchived && project.status === 'ARCHIVED') {
      return project; // Direct archived link stays inspectable for authorized users
    }
    return project;
  }

  getModule(
    projectCode: string,
    moduleCode: string,
    options?: { includeArchived?: boolean },
  ): HelpModuleDefinition | undefined {
    // Once a user is authorized for the application/project, all modules and details are unrestricted.
    const project = this.getProject(projectCode, options);
    if (!project) return undefined;
    const normalizedModule = normalizeCode(moduleCode);
    return project.modules.find((mod) => normalizeCode(mod.moduleCode) === normalizedModule);
  }

  getQuickLinks(): QuickLinkDefinition[] {
    return this.quickLinks.filter((link) => this.isProjectAuthorized(link.projectCode));
  }

  registerProject(project: HelpProjectDefinition): void {
    const key = normalizeCode(project.projectCode);
    const existing = this.projects.get(key);
    const mergedModules = mergeModules(existing?.modules ?? [], project.modules);
    this.projects.set(key, {
      ...existing,
      ...project,
      modules: mergedModules,
    });
    if (this.authorizedProjectCodes !== null) {
      this.authorizedProjectCodes.add(key);
    }
    this.notify();
  }

  applyAuthorizedProjects(response: AuthorizedHelpRegistryResponse): void {
    // Reset to base definitions before applying current user's authorized projects
    this.projects.clear();
    for (const [key, baseProject] of this.initialProjects.entries()) {
      this.projects.set(key, {
        ...baseProject,
        modules: [...baseProject.modules],
      });
    }

    const authorizedSet = new Set<string>(
      response.authorizedProjectCodes.filter(Boolean).map(normalizeCode),
    );

    let nextOrder = 100;
    for (const remote of response.projects) {
      if (!remote.projectCode?.trim()) continue;
      const key = normalizeCode(remote.projectCode);
      authorizedSet.add(key);

      const existing = this.projects.get(key);
      const mappedStatus = remote.isArchived || remote.status === 'ARCHIVED' || remote.status === 'RETIRED'
        ? 'ARCHIVED'
        : 'ACTIVE';

      if (existing) {
        this.projects.set(key, {
          ...existing,
          name: existing.name || remote.name,
          description: existing.description || remote.description || `Documentation for ${remote.name}.`,
          iconUrl: remote.iconUrl ?? existing.iconUrl,
          updatedAt: remote.updatedAt ?? existing.updatedAt,
          status: mappedStatus,
          source: 'merged',
        });
      } else {
        this.projects.set(key, {
          projectCode: remote.projectCode.trim(),
          name: remote.name.trim(),
          description: remote.description?.trim() || `Registered Nexa application (${remote.projectCode}).`,
          order: nextOrder++,
          status: mappedStatus,
          contentLocation: `src/content/${remote.projectCode.trim().toLowerCase()}`,
          iconUrl: remote.iconUrl,
          updatedAt: remote.updatedAt,
          source: 'app-service',
          modules: [
            {
              moduleCode: 'overview',
              name: 'Getting Started',
              description: `Overview and operational guides for ${remote.name}.`,
              order: 10,
              contentLocation: `src/content/${remote.projectCode.trim().toLowerCase()}/overview`,
            },
          ],
        });
      }
    }

    this.authorizedProjectCodes = authorizedSet;
    this.notify();
  }

  clearAuthorization(): void {
    this.projects.clear();
    for (const [key, baseProject] of this.initialProjects.entries()) {
      this.projects.set(key, {
        ...baseProject,
        modules: [...baseProject.modules],
      });
    }
    this.authorizedProjectCodes = this.remoteClient ? new Set<string>() : null;
    this.notify();
  }

  async syncWithRemoteRegistry(includeArchived = true, accessToken?: string): Promise<HelpProjectDefinition[]> {
    if (!this.remoteClient) {
      return this.getProjects({ includeArchived });
    }
    if (!accessToken) {
      this.clearAuthorization();
      return [];
    }

    const authorizedResponse = await this.remoteClient.fetchAuthorizedRegistry(includeArchived, accessToken);
    this.applyAuthorizedProjects(authorizedResponse);
    return this.getProjects({ includeArchived });
  }

  subscribe(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  private notify(): void {
    for (const listener of this.listeners) {
      listener();
    }
  }
}

function normalizeCode(code: string): string {
  return code.trim().toLowerCase();
}

function mergeModules(
  existing: HelpModuleDefinition[],
  incoming: HelpModuleDefinition[],
): HelpModuleDefinition[] {
  const byCode = new Map<string, HelpModuleDefinition>();
  for (const mod of existing) {
    byCode.set(normalizeCode(mod.moduleCode), mod);
  }
  for (const mod of incoming) {
    byCode.set(normalizeCode(mod.moduleCode), mod);
  }
  return Array.from(byCode.values()).sort((a, b) => a.order - b.order || a.name.localeCompare(b.name));
}
