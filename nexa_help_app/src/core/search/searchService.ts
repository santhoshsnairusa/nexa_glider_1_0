import type { IContentService } from '../content/contentService';
import type { HelpTopic } from '../content/contentTypes';
import type { IProjectRegistryService } from '../registry/projectRegistryService';
import type { HelpProjectDefinition } from '../registry/registryTypes';

export interface HelpSearchQuery {
  query?: string;
  projectCode?: string;
  moduleCode?: string;
  role?: string;
  includeArchived?: boolean;
}

export interface HelpSearchResult {
  topic: HelpTopic;
  projectName: string;
  moduleName: string;
  isArchived: boolean;
  score: number;
  matchedFields: string[];
}

interface IndexedTopicDocument {
  topic: HelpTopic;
  projectName: string;
  moduleName: string;
  isArchived: boolean;
  searchableTitle: string;
  searchableSummary: string;
  searchableTags: string;
  searchableHeadings: string;
  searchableBody: string;
  searchableContext: string;
}

export interface ISearchService {
  rebuildIndex(): void;
  search(request: HelpSearchQuery): HelpSearchResult[];
  filterProjects(projects: HelpProjectDefinition[], query?: string): HelpProjectDefinition[];
}

export class HelpSearchService implements ISearchService {
  private readonly registry: IProjectRegistryService;
  private readonly content: IContentService;
  private index: IndexedTopicDocument[] = [];

  constructor(registry: IProjectRegistryService, content: IContentService) {
    this.registry = registry;
    this.content = content;
    this.rebuildIndex();
    this.registry.subscribe(() => this.rebuildIndex());
  }

  rebuildIndex(): void {
    const authorizedProjects = this.registry.getProjects({ includeArchived: true });
    const projectMap = new Map(authorizedProjects.map((project) => [project.projectCode.toLowerCase(), project]));

    this.index = this.content
      .listTopics()
      .filter((topic) => projectMap.has(topic.projectCode.toLowerCase()))
      .map((topic) => {
        const project = projectMap.get(topic.projectCode.toLowerCase())!;
        const moduleDef = project.modules.find(
          (mod) => mod.moduleCode.toLowerCase() === topic.moduleCode.toLowerCase(),
        );

        const projectName = project.name;
        const moduleName = moduleDef?.name ?? topic.moduleCode;
        return {
          topic,
          projectName,
          moduleName,
          isArchived: project.status === 'ARCHIVED',
          searchableTitle: topic.title.toLowerCase(),
          searchableSummary: topic.summary.toLowerCase(),
          searchableTags: topic.tags.join(' ').toLowerCase(),
          searchableHeadings: topic.headings.map((h) => h.text).join(' ').toLowerCase(),
          searchableBody: topic.body.toLowerCase(),
          searchableContext: `${topic.projectCode} ${projectName} ${topic.moduleCode} ${moduleName}`.toLowerCase(),
        };
      });
  }

  search(request: HelpSearchQuery): HelpSearchResult[] {
    const projectFilter = request.projectCode?.trim().toLowerCase();
    const moduleFilter = request.moduleCode?.trim().toLowerCase();
    const roleFilter = request.role?.trim().toLowerCase();
    const terms = (request.query ?? '')
      .trim()
      .toLowerCase()
      .split(/\s+/)
      .filter(Boolean);

    const results: HelpSearchResult[] = [];

    for (const doc of this.index) {
      if (!request.includeArchived && doc.isArchived && !projectFilter) {
        continue;
      }
      if (projectFilter && doc.topic.projectCode.toLowerCase() !== projectFilter) {
        continue;
      }
      if (moduleFilter && doc.topic.moduleCode.toLowerCase() !== moduleFilter) {
        continue;
      }
      if (roleFilter && !doc.topic.roles.some((r) => r.toLowerCase() === roleFilter)) {
        continue;
      }

      if (terms.length === 0) {
        results.push({
          topic: doc.topic,
          projectName: doc.projectName,
          moduleName: doc.moduleName,
          isArchived: doc.isArchived,
          score: 1,
          matchedFields: [],
        });
        continue;
      }

      let score = 0;
      const matched = new Set<string>();
      let allTermsMatched = true;

      for (const term of terms) {
        let termScore = 0;
        if (doc.searchableTitle.includes(term)) {
          termScore += 10;
          matched.add('title');
        }
        if (doc.searchableTags.includes(term)) {
          termScore += 7;
          matched.add('tags');
        }
        if (doc.searchableSummary.includes(term)) {
          termScore += 5;
          matched.add('summary');
        }
        if (doc.searchableHeadings.includes(term)) {
          termScore += 4;
          matched.add('headings');
        }
        if (doc.searchableContext.includes(term)) {
          termScore += 3;
          matched.add('context');
        }
        if (doc.searchableBody.includes(term)) {
          termScore += 1;
          matched.add('content');
        }

        if (termScore === 0) {
          allTermsMatched = false;
          break;
        }
        score += termScore;
      }

      if (allTermsMatched) {
        results.push({
          topic: doc.topic,
          projectName: doc.projectName,
          moduleName: doc.moduleName,
          isArchived: doc.isArchived,
          score,
          matchedFields: Array.from(matched),
        });
      }
    }

    return results.sort(
      (left, right) => right.score - left.score || right.topic.updatedAt.localeCompare(left.topic.updatedAt),
    );
  }

  filterProjects(projects: HelpProjectDefinition[], query?: string): HelpProjectDefinition[] {
    const terms = (query ?? '')
      .trim()
      .toLowerCase()
      .split(/\s+/)
      .filter(Boolean);

    if (terms.length === 0) {
      return projects;
    }

    return projects.filter((project) => {
      const moduleText = project.modules.map((mod) => `${mod.moduleCode} ${mod.name} ${mod.description}`).join(' ');
      const topicMatches = this.search({
        query,
        projectCode: project.projectCode,
        includeArchived: true,
      }).length > 0;
      const haystack = `${project.projectCode} ${project.name} ${project.description} ${moduleText}`.toLowerCase();
      return topicMatches || terms.every((term) => haystack.includes(term));
    });
  }
}
