import { parseMarkdownTopic } from './frontmatterParser';
import type { HelpTopic } from './contentTypes';

const rawMarkdownFiles = import.meta.glob('../../content/**/*.md', {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>;

export interface IContentService {
  listTopics(): HelpTopic[];
  listTopicsByProject(projectCode: string): HelpTopic[];
  listTopicsByModule(projectCode: string, moduleCode: string): HelpTopic[];
  getTopic(projectCode: string, moduleCode: string, topicSlug: string): HelpTopic | undefined;
  listRecentlyUpdated(limit?: number): HelpTopic[];
  listAvailableRoles(): string[];
  addTopic(topic: HelpTopic): void;
}

export class MarkdownContentService implements IContentService {
  private readonly topics: HelpTopic[];

  constructor(initialTopics?: HelpTopic[]) {
    if (initialTopics) {
      this.topics = [...initialTopics];
    } else {
      this.topics = Object.entries(rawMarkdownFiles).map(([path, content]) =>
        parseMarkdownTopic(content, path),
      );
    }
    this.sortTopics();
  }

  listTopics(): HelpTopic[] {
    return [...this.topics];
  }

  listTopicsByProject(projectCode: string): HelpTopic[] {
    const key = normalize(projectCode);
    return this.topics.filter((topic) => normalize(topic.projectCode) === key);
  }

  listTopicsByModule(projectCode: string, moduleCode: string): HelpTopic[] {
    const projectKey = normalize(projectCode);
    const moduleKey = normalize(moduleCode);
    return this.topics.filter(
      (topic) => normalize(topic.projectCode) === projectKey && normalize(topic.moduleCode) === moduleKey,
    );
  }

  getTopic(projectCode: string, moduleCode: string, topicSlug: string): HelpTopic | undefined {
    const projectKey = normalize(projectCode);
    const moduleKey = normalize(moduleCode);
    const slugKey = normalize(topicSlug);
    return this.topics.find(
      (topic) =>
        normalize(topic.projectCode) === projectKey &&
        normalize(topic.moduleCode) === moduleKey &&
        normalize(topic.topicSlug) === slugKey,
    );
  }

  listRecentlyUpdated(limit = 6): HelpTopic[] {
    return [...this.topics]
      .sort((left, right) => right.updatedAt.localeCompare(left.updatedAt) || left.title.localeCompare(right.title))
      .slice(0, limit);
  }

  listAvailableRoles(): string[] {
    const roles = new Set<string>();
    for (const topic of this.topics) {
      for (const role of topic.roles) {
        if (role.trim()) roles.add(role.trim());
      }
    }
    return Array.from(roles).sort((left, right) => left.localeCompare(right));
  }

  addTopic(topic: HelpTopic): void {
    this.topics.push(topic);
    this.sortTopics();
  }

  private sortTopics(): void {
    this.topics.sort(
      (left, right) =>
        left.projectCode.localeCompare(right.projectCode) ||
        left.moduleCode.localeCompare(right.moduleCode) ||
        left.title.localeCompare(right.title),
    );
  }
}

function normalize(value: string): string {
  return value.trim().toLowerCase();
}
