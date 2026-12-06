export interface RelatedTopicReference {
  projectCode: string;
  moduleCode: string;
  topicSlug: string;
}

export interface HelpTopicMetadata {
  projectCode: string;
  moduleCode: string;
  topicSlug: string;
  title: string;
  summary: string;
  roles: string[];
  tags: string[];
  contentVersion: string;
  updatedAt: string;
  relatedTopics: RelatedTopicReference[];
  workflowDiagramId?: string;
}

export interface HelpHeading {
  id: string;
  text: string;
  level: 2 | 3;
}

export interface HelpTopic extends HelpTopicMetadata {
  body: string;
  headings: HelpHeading[];
  sourcePath: string;
}
