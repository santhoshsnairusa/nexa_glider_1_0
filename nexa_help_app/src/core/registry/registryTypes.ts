export type ProjectStatus = 'ACTIVE' | 'PUBLISHED' | 'ARCHIVED';

export interface HelpModuleDefinition {
  moduleCode: string;
  name: string;
  description: string;
  order: number;
  contentLocation: string;
  workflowDiagramId?: string;
}

export interface HelpProjectDefinition {
  projectCode: string;
  name: string;
  description: string;
  order: number;
  status: ProjectStatus;
  contentLocation: string;
  iconUrl?: string | null;
  source?: 'registry' | 'app-service' | 'merged';
  updatedAt?: string;
  modules: HelpModuleDefinition[];
}

export interface QuickLinkDefinition {
  label: string;
  description: string;
  projectCode: string;
  moduleCode: string;
  topicSlug: string;
  anchor?: string;
}

export interface HelpRegistryFile {
  version: string;
  projects: HelpProjectDefinition[];
  quickLinks: QuickLinkDefinition[];
}

export interface RemoteRegistryProjectDto {
  projectCode: string;
  name: string;
  description?: string | null;
  status: string;
  isArchived: boolean;
  iconUrl?: string | null;
  updatedAt?: string;
}

export interface AuthorizedHelpRegistryResponse {
  projects: RemoteRegistryProjectDto[];
  authorizedProjectCodes: string[];
  isPlatformAdmin: boolean;
}
