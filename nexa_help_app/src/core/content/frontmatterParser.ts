import type { HelpHeading, HelpTopic, RelatedTopicReference } from './contentTypes';

const REQUIRED_FIELDS = [
  'projectCode',
  'moduleCode',
  'topicSlug',
  'title',
  'summary',
  'contentVersion',
  'updatedAt',
] as const;

export function slugifyHeading(text: string): string {
  return text
    .toLowerCase()
    .trim()
    .replace(/[^a-z0-9\s-]/g, '')
    .replace(/\s+/g, '-')
    .replace(/-+/g, '-');
}

export function extractHeadings(markdownBody: string): HelpHeading[] {
  const headings: HelpHeading[] = [];
  const lines = markdownBody.split(/\r?\n/);
  let inCodeFence = false;

  for (const line of lines) {
    if (line.trim().startsWith('```')) {
      inCodeFence = !inCodeFence;
      continue;
    }
    if (inCodeFence) continue;

    const match = /^(#{2,3})\s+(.+)$/.exec(line.trim());
    if (!match) continue;

    const level = match[1].length as 2 | 3;
    const text = match[2].trim();
    headings.push({
      id: slugifyHeading(text),
      text,
      level,
    });
  }

  return headings;
}

export function parseMarkdownTopic(raw: string, sourcePath: string): HelpTopic {
  const normalized = raw.replace(/\r\n/g, '\n');
  const match = /^---\n([\s\S]*?)\n---\n([\s\S]*)$/.exec(normalized);
  if (!match) {
    throw new Error(`Help topic "${sourcePath}" is missing YAML frontmatter.`);
  }

  const rawFrontmatter = match[1];
  const body = match[2].trim();
  const scalarFields: Record<string, string> = {};
  const listFields: Record<string, string[]> = {};
  let currentListKey: string | null = null;

  for (const rawLine of rawFrontmatter.split('\n')) {
    const line = rawLine.trim();
    if (!line || line.startsWith('#')) continue;

    if (line.startsWith('- ') && currentListKey) {
      listFields[currentListKey].push(stripQuotes(line.slice(2).trim()));
      continue;
    }

    currentListKey = null;
    const colonIndex = line.indexOf(':');
    if (colonIndex === -1) continue;

    const key = line.slice(0, colonIndex).trim();
    const value = line.slice(colonIndex + 1).trim();

    if (value === '') {
      listFields[key] = [];
      currentListKey = key;
    } else if (value.startsWith('[') && value.endsWith(']')) {
      listFields[key] = value
        .slice(1, -1)
        .split(',')
        .map((item) => stripQuotes(item.trim()))
        .filter(Boolean);
    } else {
      scalarFields[key] = stripQuotes(value);
    }
  }

  for (const field of REQUIRED_FIELDS) {
    if (!scalarFields[field]) {
      throw new Error(`Help topic "${sourcePath}" is missing required frontmatter field "${field}".`);
    }
  }

  const relatedTopics: RelatedTopicReference[] = (listFields.relatedTopics ?? [])
    .map((entry) => {
      const parts = entry.split('/').map((part) => part.trim()).filter(Boolean);
      if (parts.length !== 3) return null;
      return { projectCode: parts[0], moduleCode: parts[1], topicSlug: parts[2] };
    })
    .filter((item): item is RelatedTopicReference => item !== null);

  return {
    projectCode: scalarFields.projectCode,
    moduleCode: scalarFields.moduleCode,
    topicSlug: scalarFields.topicSlug,
    title: scalarFields.title,
    summary: scalarFields.summary,
    roles: listFields.roles ?? [],
    tags: listFields.tags ?? [],
    contentVersion: scalarFields.contentVersion,
    updatedAt: scalarFields.updatedAt,
    relatedTopics,
    workflowDiagramId: scalarFields.workflowDiagramId,
    body,
    headings: extractHeadings(body),
    sourcePath,
  };
}

function stripQuotes(value: string): string {
  if ((value.startsWith('"') && value.endsWith('"')) || (value.startsWith("'") && value.endsWith("'"))) {
    return value.slice(1, -1);
  }
  return value;
}
