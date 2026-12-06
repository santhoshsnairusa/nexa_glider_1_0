import { describe, expect, it } from 'vitest';
import { MarkdownContentService } from '../content/contentService';
import { ProjectRegistryService, type IRemoteApplicationRegistryClient } from './projectRegistryService';
import { HelpSearchService } from '../search/searchService';

describe('ProjectRegistryService, MarkdownContentService, and HelpSearchService', () => {
  it('loads all version-controlled Markdown topics with valid typed metadata', () => {
    const content = new MarkdownContentService();
    const topics = content.listTopics();
    expect(topics.length).toBeGreaterThanOrEqual(10);

    for (const topic of topics) {
      expect(topic.projectCode).toBeTruthy();
      expect(topic.moduleCode).toBeTruthy();
      expect(topic.topicSlug).toBeTruthy();
      expect(topic.title).toBeTruthy();
      expect(topic.summary).toBeTruthy();
      expect(topic.contentVersion).toBeTruthy();
      expect(topic.updatedAt).toBeTruthy();
      expect(Array.isArray(topic.roles)).toBe(true);
      expect(Array.isArray(topic.tags)).toBe(true);
      expect(Array.isArray(topic.relatedTopics)).toBe(true);
    }
  });

  it('merges authorized remote applications without duplicating records and excludes unauthorized projects from registry and search', async () => {
    const remoteClient: IRemoteApplicationRegistryClient = {
      async fetchAuthorizedRegistry() {
        return {
          isPlatformAdmin: false,
          authorizedProjectCodes: ['nexa-manager', 'nexa-fleet', 'nexa-retired-erp'],
          projects: [
            {
              projectCode: 'nexa-manager',
              name: 'Nexa Apps Manager',
              description: 'Live description',
              status: 'ACTIVE',
              isArchived: false,
            },
            {
              projectCode: 'nexa-fleet',
              name: 'Nexa Fleet Operations',
              description: 'Maritime vessel operations and crew tracking.',
              status: 'ACTIVE',
              isArchived: false,
            },
            {
              projectCode: 'nexa-retired-erp',
              name: 'Retired ERP Bridge',
              description: 'Archived ERP connector.',
              status: 'ARCHIVED',
              isArchived: true,
            },
          ],
        };
      },
    };

    const registry = new ProjectRegistryService(undefined, remoteClient);
    const content = new MarkdownContentService();
    const search = new HelpSearchService(registry, content);

    await registry.syncWithRemoteRegistry(true, 'valid-token');

    const activeProjects = registry.getProjects({ includeArchived: false });
    expect(activeProjects.filter((p) => p.projectCode === 'nexa-manager')).toHaveLength(1);
    expect(activeProjects.some((p) => p.projectCode === 'nexa-fleet')).toBe(true);
    expect(activeProjects.some((p) => p.projectCode === 'nexa-retired-erp')).toBe(false);
    // Unauthorized project (nexa-auth) must NOT be exposed in registry, quick links, or search
    expect(activeProjects.some((p) => p.projectCode === 'nexa-auth')).toBe(false);
    expect(registry.getProject('nexa-auth')).toBeUndefined();
    expect(registry.getQuickLinks().some((link) => link.projectCode === 'nexa-auth')).toBe(false);
    expect(search.search({ query: 'RBAC' }).some((res) => res.topic.projectCode === 'nexa-auth')).toBe(false);

    // Authorized project exposes all its modules without sub-module restrictions
    const manager = registry.getProject('nexa-manager');
    expect(manager?.modules.length).toBeGreaterThanOrEqual(7);
    expect(registry.getModule('nexa-manager', 'approvals')).toBeDefined();
    expect(registry.getModule('nexa-manager', 'packages-features')).toBeDefined();

    const allProjects = registry.getProjects({ includeArchived: true });
    expect(allProjects.some((p) => p.projectCode === 'nexa-retired-erp')).toBe(true);

    const filtered = search.filterProjects(activeProjects, 'vessel');
    expect(filtered.map((p) => p.projectCode)).toEqual(['nexa-fleet']);
  });

  it('scopes search by project, module, role, and archived flag', () => {
    const registry = new ProjectRegistryService();
    const content = new MarkdownContentService();
    const search = new HelpSearchService(registry, content);

    const managerScoped = search.search({ query: 'seat', projectCode: 'nexa-manager' });
    expect(managerScoped.length).toBeGreaterThan(0);
    expect(managerScoped.every((item) => item.topic.projectCode === 'nexa-manager')).toBe(true);

    const moduleScoped = search.search({
      query: 'immutable',
      projectCode: 'nexa-manager',
      moduleCode: 'packages-features',
    });
    expect(moduleScoped).toHaveLength(1);
    expect(moduleScoped[0].topic.topicSlug).toBe('packages-and-features');

    const withoutArchived = search.search({ query: 'Next.js', includeArchived: false });
    expect(withoutArchived.some((item) => item.isArchived)).toBe(false);

    const withArchived = search.search({ query: 'Next.js', includeArchived: true });
    expect(withArchived.some((item) => item.topic.projectCode === 'nexa-legacy-portal')).toBe(true);
  });
});
