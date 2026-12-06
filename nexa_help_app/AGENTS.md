# Nexa Help App Agent Rules

- React, TypeScript, Vite, Tailwind CSS, React Router, and Vitest.
- Maintain separate registry, content, search, routing, and presentation layers wired via `src/core/di/container.ts`.
- Never hardcode individual projects or modules into UI components; all discovery must flow from `helpRegistry.json` merged with the existing application registry service (`app_service`).
- Store help articles as version-controlled Markdown under `src/content/<projectCode>/<moduleCode>/<topicSlug>.md` with full typed frontmatter: `projectCode`, `moduleCode`, `topicSlug`, `title`, `summary`, `roles`, `tags`, `contentVersion`, `updatedAt`, `relatedTopics`.
- Help access requires an authenticated Nexa session and is authorized per corresponding application via backend endpoints (`GET /api/v1/help/registry`, `GET /api/v1/help/projects/{projectCode}/authorize`). Once authorized for an application, all modules, sub-modules, topics, and details within that application are unrestricted. Role filtering in the UI is informational only.
- Never place credentials, tokens, or personal data in help URLs, and never store refresh tokens in browser storage.
- For every new or changed project, module, workflow, permission, validation rule, or public API, update the corresponding help documentation and registry metadata in the same delivery. Reuse existing topics, verify contextual links, and record documentation status in AI-STATUS.md.
- Cross-project documentation changes must be committed to the help repository and deployed through its pipeline; changes in another repository must not be reported as published until that deployment succeeds.
