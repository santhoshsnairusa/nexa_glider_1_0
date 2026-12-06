import { Archive, ArrowRight, FileText, Search } from 'lucide-react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { useHelpServices } from '../../core/di/container';
import { buildHelpPath } from '../../core/routing/helpUrlBuilder';
import { InteractiveWorkflowDiagram } from '../diagrams/InteractiveWorkflowDiagram';
import { getWorkflowDiagram } from '../diagrams/workflowDiagrams';
import { useHelpProjects } from '../useHelpRegistry';
import { AccessDeniedHelpPage } from './AccessDeniedHelpPage';
import { NotFoundHelpPage } from './NotFoundHelpPage';

export function ProjectHelpPage() {
  const { projectCode = '' } = useParams();
  const [searchParams, setSearchParams] = useSearchParams();
  const { registry, content, search } = useHelpServices();
  const includeArchived = searchParams.get('archived') === 'true';
  const query = searchParams.get('q') ?? '';

  // Subscribe to registry updates
  useHelpProjects(true);
  if (!registry.isProjectAuthorized(projectCode)) {
    if (registry.isKnownProject(projectCode)) {
      return <AccessDeniedHelpPage projectCode={projectCode} />;
    }
    return (
      <NotFoundHelpPage
        title="Project Not Found"
        message={`No registered help project matches "${projectCode}".`}
      />
    );
  }

  const project = registry.getProject(projectCode, { includeArchived: true });

  if (!project) {
    return (
      <NotFoundHelpPage
        title="Project Not Found"
        message={`No registered help project matches "${projectCode}".`}
      />
    );
  }

  const scopedResults = search.search({
    query,
    projectCode: project.projectCode,
    includeArchived: true,
  });

  const uniqueDiagramIds = Array.from(
    new Set(project.modules.map((mod) => mod.workflowDiagramId).filter((id): id is string => Boolean(id))),
  );
  const diagrams = uniqueDiagramIds
    .map((id) => getWorkflowDiagram(id))
    .filter((diagram): diagram is NonNullable<typeof diagram> => Boolean(diagram));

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
          { label: project.name },
        ]}
      />

      {project.status === 'ARCHIVED' && (
        <div className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">
          <Archive className="h-4 w-4 shrink-0" />
          This project is archived. Documentation is preserved for historical and migration reference.
        </div>
      )}

      <div className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div>
            <span className="font-mono text-xs font-semibold uppercase tracking-wide text-indigo-600">
              {project.projectCode}
            </span>
            <h1 className="mt-1 text-2xl font-extrabold text-slate-900">{project.name}</h1>
            <p className="mt-2 max-w-3xl text-sm text-slate-600">{project.description}</p>
          </div>
          <span className="rounded-full bg-slate-100 px-3 py-1 text-xs font-semibold text-slate-700">
            {project.modules.length} {project.modules.length === 1 ? 'module' : 'modules'}
          </span>
        </div>

        <div className="relative mt-5 max-w-xl">
          <Search className="pointer-events-none absolute top-1/2 left-3.5 h-4 w-4 -translate-y-1/2 text-slate-400" />
          <input
            type="search"
            aria-label={`Search within ${project.name}`}
            value={query}
            onChange={(event) => updateQuery(event.target.value)}
            placeholder={`Search within ${project.name}...`}
            className="w-full rounded-lg border border-slate-200 bg-slate-50 py-2.5 pr-4 pl-10 text-sm text-slate-900 focus:border-indigo-400 focus:bg-white focus:outline-none focus:ring-2 focus:ring-indigo-200"
          />
        </div>
      </div>

      {query.trim() && (
        <section aria-label="Scoped project search results" className="space-y-3">
          <h2 className="text-base font-bold text-slate-900">
            Search Results in {project.name} ({scopedResults.length})
          </h2>
          {scopedResults.length === 0 ? (
            <div className="rounded-xl border border-slate-200 bg-white p-5 text-sm text-slate-600">
              No topics in {project.name} matched "{query}".
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
              {scopedResults.map((result) => (
                <Link
                  key={`${result.topic.moduleCode}-${result.topic.topicSlug}`}
                  to={buildHelpPath({
                    projectCode: result.topic.projectCode,
                    moduleCode: result.topic.moduleCode,
                    topicSlug: result.topic.topicSlug,
                    query,
                    includeArchived,
                  })}
                  className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs transition hover:border-indigo-300"
                >
                  <span className="text-xs font-semibold text-indigo-600">{result.moduleName}</span>
                  <h3 className="mt-1 text-base font-bold text-slate-900">{result.topic.title}</h3>
                  <p className="mt-1 text-sm text-slate-600">{result.topic.summary}</p>
                </Link>
              ))}
            </div>
          )}
        </section>
      )}

      <section aria-label="Project modules" className="space-y-3">
        <h2 className="text-lg font-bold text-slate-900">Modules</h2>
        <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
          {project.modules.map((mod) => {
            const topics = content.listTopicsByModule(project.projectCode, mod.moduleCode);
            return (
              <div
                key={mod.moduleCode}
                className="flex flex-col rounded-xl border border-slate-200 bg-white p-5 shadow-xs"
              >
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <Link
                      to={buildHelpPath({
                        projectCode: project.projectCode,
                        moduleCode: mod.moduleCode,
                        query,
                        includeArchived,
                      })}
                      className="text-base font-bold text-slate-900 hover:text-indigo-700"
                    >
                      {mod.name}
                    </Link>
                    <p className="mt-1 text-sm text-slate-600">{mod.description}</p>
                  </div>
                  <span className="shrink-0 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-semibold text-slate-600">
                    {topics.length} {topics.length === 1 ? 'topic' : 'topics'}
                  </span>
                </div>

                <div className="mt-4 flex-1 border-t border-slate-100 pt-3">
                  {topics.length === 0 ? (
                    <p className="text-sm italic text-slate-500">Documentation coming soon.</p>
                  ) : (
                    <ul className="space-y-1.5">
                      {topics.map((topic) => (
                        <li key={topic.topicSlug}>
                          <Link
                            to={buildHelpPath({
                              projectCode: project.projectCode,
                              moduleCode: mod.moduleCode,
                              topicSlug: topic.topicSlug,
                              includeArchived,
                            })}
                            className="inline-flex items-center gap-2 text-sm font-medium text-indigo-700 hover:text-indigo-900"
                          >
                            <FileText className="h-3.5 w-3.5 shrink-0" />
                            <span>{topic.title}</span>
                          </Link>
                        </li>
                      ))}
                    </ul>
                  )}
                </div>

                <div className="mt-4 pt-2">
                  <Link
                    to={buildHelpPath({
                      projectCode: project.projectCode,
                      moduleCode: mod.moduleCode,
                      includeArchived,
                    })}
                    className="inline-flex items-center gap-1 text-xs font-semibold text-slate-600 hover:text-indigo-700"
                  >
                    Open module help <ArrowRight className="h-3.5 w-3.5" />
                  </Link>
                </div>
              </div>
            );
          })}
        </div>
      </section>

      {diagrams.length > 0 && (
        <section aria-label="Interactive workflows" className="space-y-4">
          <h2 className="text-lg font-bold text-slate-900">Interactive Workflows</h2>
          {diagrams.map((diagram) => (
            <InteractiveWorkflowDiagram key={diagram.id} diagram={diagram} />
          ))}
        </section>
      )}
    </div>
  );
}
