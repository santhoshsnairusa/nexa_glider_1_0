import { useState } from 'react';
import { ArrowRight, FileText, Search } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { useHelpServices } from '../../core/di/container';
import { buildHelpPath } from '../../core/routing/helpUrlBuilder';
import { InteractiveWorkflowDiagram } from '../diagrams/InteractiveWorkflowDiagram';
import { getWorkflowDiagram } from '../diagrams/workflowDiagrams';
import { useHelpProjects } from '../useHelpRegistry';
import { AccessDeniedHelpPage } from './AccessDeniedHelpPage';
import { NotFoundHelpPage } from './NotFoundHelpPage';

export function ModuleHelpPage() {
  const { projectCode = '', moduleCode = '' } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  const [selectedRole, setSelectedRole] = useState('');
  const { registry, content, search } = useHelpServices();

  const includeArchived = searchParams.get('archived') === 'true';
  const query = searchParams.get('q') ?? '';

  useHelpProjects(true);
  if (!registry.isProjectAuthorized(projectCode)) {
    if (registry.isKnownProject(projectCode)) {
      return <AccessDeniedHelpPage projectCode={projectCode} />;
    }
    return (
      <NotFoundHelpPage
        title="Module Not Found"
        message={`No help module "${moduleCode}" was found under project "${projectCode}".`}
      />
    );
  }

  const project = registry.getProject(projectCode, { includeArchived: true });
  const moduleDef = registry.getModule(projectCode, moduleCode, { includeArchived: true });

  if (!project || !moduleDef) {
    return (
      <NotFoundHelpPage
        title="Module Not Found"
        message={`No help module "${moduleCode}" was found under project "${projectCode}".`}
      />
    );
  }

  const allModuleTopics = content.listTopicsByModule(project.projectCode, moduleDef.moduleCode);
  const moduleRoles = Array.from(new Set(allModuleTopics.flatMap((topic) => topic.roles))).sort();
  const filteredResults = search.search({
    query,
    projectCode: project.projectCode,
    moduleCode: moduleDef.moduleCode,
    role: selectedRole || undefined,
    includeArchived: true,
  });

  const diagram = getWorkflowDiagram(moduleDef.workflowDiagramId);

  const updateQuery = (value: string) => {
    const next = new URLSearchParams(searchParams);
    if (value.trim()) next.set('q', value);
    else next.delete('q');
    setSearchParams(next, { replace: true });
  };

  return (
    <div className="space-y-6">
      <Breadcrumbs
        items={[
          { label: 'Help Home', to: buildHelpPath({ includeArchived }) },
          { label: project.name, to: buildHelpPath({ projectCode: project.projectCode, includeArchived }) },
          { label: moduleDef.name },
        ]}
      />

      <div className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
        <span className="font-mono text-xs font-semibold uppercase tracking-wide text-indigo-600">
          {project.projectCode} / {moduleDef.moduleCode}
        </span>
        <h1 className="mt-1 text-2xl font-extrabold text-slate-900">{moduleDef.name}</h1>
        <p className="mt-2 text-sm text-slate-600">{moduleDef.description}</p>

        <div className="mt-4 flex flex-col gap-3 sm:flex-row sm:items-center">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute top-1/2 left-3.5 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input
              type="search"
              aria-label={`Search within ${moduleDef.name}`}
              value={query}
              onChange={(event) => updateQuery(event.target.value)}
              placeholder={`Search within ${moduleDef.name}...`}
              className="w-full rounded-lg border border-slate-200 bg-slate-50 py-2 pr-4 pl-10 text-sm text-slate-900 focus:border-indigo-400 focus:bg-white focus:outline-none focus:ring-2 focus:ring-indigo-200"
            />
          </div>

          {moduleRoles.length > 0 && (
            <select
              aria-label="Filter module topics by role"
              value={selectedRole}
              onChange={(event) => setSelectedRole(event.target.value)}
              className="rounded-lg border border-slate-200 bg-white px-3 py-2 text-sm text-slate-700"
            >
              <option value="">All roles (informational)</option>
              {moduleRoles.map((role) => (
                <option key={role} value={role}>{role}</option>
              ))}
            </select>
          )}
        </div>
      </div>

      {allModuleTopics.length === 0 ? (
        <div className="rounded-xl border border-dashed border-slate-300 bg-white p-8 text-center">
          <p className="text-base font-semibold text-slate-800">Documentation coming soon.</p>
          <p className="mt-1 text-sm text-slate-500">
            This module is registered in the shared help registry and will automatically publish topics once Markdown files are added under{' '}
            <code className="rounded bg-slate-100 px-1.5 py-0.5 text-xs">{moduleDef.contentLocation}</code>.
          </p>
        </div>
      ) : filteredResults.length === 0 ? (
        <div className="rounded-xl border border-slate-200 bg-white p-6 text-sm text-slate-600">
          No topics in {moduleDef.name} matched your current search filter.
        </div>
      ) : (
        <div className="space-y-3">
          {filteredResults.map(({ topic }) => (
            <Link
              key={topic.topicSlug}
              to={buildHelpPath({
                projectCode: topic.projectCode,
                moduleCode: topic.moduleCode,
                topicSlug: topic.topicSlug,
                query,
                includeArchived,
              })}
              className="group block rounded-xl border border-slate-200 bg-white p-5 shadow-xs transition hover:border-indigo-300 hover:shadow-sm"
            >
              <div className="flex items-start justify-between gap-3">
                <div className="flex items-start gap-3">
                  <FileText className="mt-0.5 h-5 w-5 shrink-0 text-indigo-600" />
                  <div>
                    <h2 className="text-base font-bold text-slate-900 group-hover:text-indigo-700">
                      {topic.title}
                    </h2>
                    <p className="mt-1 text-sm text-slate-600">{topic.summary}</p>
                    <div className="mt-3 flex flex-wrap gap-1.5">
                      {topic.tags.map((tag) => (
                        <span key={tag} className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-600">
                          #{tag}
                        </span>
                      ))}
                    </div>
                  </div>
                </div>
                <ArrowRight className="h-4 w-4 shrink-0 text-slate-400 group-hover:text-indigo-600" />
              </div>
            </Link>
          ))}
        </div>
      )}

      {diagram && <InteractiveWorkflowDiagram diagram={diagram} />}
    </div>
  );
}
