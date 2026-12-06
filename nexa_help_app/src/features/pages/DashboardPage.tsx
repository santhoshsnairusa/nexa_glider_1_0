import { useState } from 'react';
import { Archive, ArrowRight, Clock, Compass, FolderKanban, Search, ShieldAlert } from 'lucide-react';
import { Link, useSearchParams } from 'react-router-dom';
import { useHelpServices } from '../../core/di/container';
import { buildHelpPath } from '../../core/routing/helpUrlBuilder';
import { useHelpProjects } from '../useHelpRegistry';

export function DashboardPage() {
  const { registry, content, search } = useHelpServices();
  const [searchParams, setSearchParams] = useSearchParams();
  const [selectedRole, setSelectedRole] = useState<string>('');

  const query = searchParams.get('q') ?? '';
  const includeArchived = searchParams.get('archived') === 'true';
  const projects = useHelpProjects(includeArchived);

  const authorizedTopics = content
    .listTopics()
    .filter((topic) => registry.isProjectAuthorized(topic.projectCode));

  const availableRoles = Array.from(
    new Set(authorizedTopics.flatMap((topic) => topic.roles)),
  ).sort((left, right) => left.localeCompare(right));

  const filteredProjects = search.filterProjects(projects, query);
  const searchResults = query.trim() || selectedRole
    ? search.search({ query, role: selectedRole || undefined, includeArchived })
    : [];

  const recentlyUpdated = content
    .listRecentlyUpdated(12)
    .filter((topic) => {
      if (!registry.isProjectAuthorized(topic.projectCode)) return false;
      if (includeArchived) return true;
      const project = registry.getProject(topic.projectCode, { includeArchived: true });
      return project?.status !== 'ARCHIVED';
    })
    .slice(0, 6);

  const quickLinks = registry.getQuickLinks();

  const updateQuery = (nextValue: string) => {
    const next = new URLSearchParams(searchParams);
    if (nextValue.trim()) {
      next.set('q', nextValue);
    } else {
      next.delete('q');
    }
    setSearchParams(next, { replace: true });
  };

  return (
    <div className="space-y-8">
      <section className="rounded-2xl border border-indigo-100 bg-gradient-to-br from-indigo-600 via-indigo-700 to-slate-900 p-6 text-white shadow-sm sm:p-8">
        <div className="max-w-3xl">
          <p className="text-xs font-semibold uppercase tracking-wider text-indigo-200">
            Nexa Glider Knowledge Base
          </p>
          <h1 className="mt-1 text-2xl font-extrabold tracking-tight sm:text-3xl">
            How can we help you today?
          </h1>
          <p className="mt-2 text-sm text-indigo-100 sm:text-base">
            Explore registered Nexa projects, interactive workflows, validation rules, and operational procedures.
          </p>

          <div className="relative mt-5">
            <Search className="pointer-events-none absolute top-1/2 left-3.5 h-5 w-5 -translate-y-1/2 text-slate-400" />
            <input
              type="search"
              aria-label="Search all documentation"
              value={query}
              onChange={(event) => updateQuery(event.target.value)}
              placeholder="Search projects, modules, workflows, status codes, or troubleshooting..."
              className="w-full rounded-xl border border-white/20 bg-white py-3 pr-4 pl-11 text-sm text-slate-900 shadow-sm placeholder:text-slate-400 focus:border-indigo-300 focus:outline-none focus:ring-2 focus:ring-indigo-300"
            />
          </div>
        </div>
      </section>

      {availableRoles.length > 0 && (
        <section aria-label="Role filter" className="space-y-2">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-xs font-semibold uppercase tracking-wide text-slate-500">
              Filter by role:
            </span>
            <button
              type="button"
              onClick={() => setSelectedRole('')}
              className={`rounded-full px-3 py-1 text-xs font-semibold transition ${
                selectedRole === ''
                  ? 'bg-indigo-600 text-white'
                  : 'border border-slate-200 bg-white text-slate-600 hover:bg-slate-100'
              }`}
            >
              All roles
            </button>
            {availableRoles.map((role) => (
              <button
                key={role}
                type="button"
                onClick={() => setSelectedRole(selectedRole === role ? '' : role)}
                className={`rounded-full px-3 py-1 text-xs font-semibold transition ${
                  selectedRole === role
                    ? 'bg-indigo-600 text-white'
                    : 'border border-slate-200 bg-white text-slate-600 hover:bg-slate-100'
                }`}
              >
                {role}
              </button>
            ))}
          </div>
          <p className="flex items-center gap-1.5 text-xs text-slate-500">
            <ShieldAlert className="h-3.5 w-3.5 text-slate-400" />
            Help is authorized per application. Once authorized for an application, all of its modules and details are accessible; role filters are informational only.
          </p>
        </section>
      )}

      {(query.trim() || selectedRole) && (
        <section aria-label="Search results" className="space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="text-lg font-bold text-slate-900">
              Matching Topics ({searchResults.length})
            </h2>
            <button
              type="button"
              onClick={() => {
                updateQuery('');
                setSelectedRole('');
              }}
              className="text-xs font-semibold text-indigo-600 hover:text-indigo-800"
            >
              Clear filters
            </button>
          </div>
          {searchResults.length === 0 ? (
            <div className="rounded-xl border border-slate-200 bg-white p-6 text-sm text-slate-600">
              No help topics matched your current filter. Try a broader term or toggle archived projects.
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
              {searchResults.map((result) => (
                <Link
                  key={`${result.topic.projectCode}-${result.topic.moduleCode}-${result.topic.topicSlug}`}
                  to={buildHelpPath({
                    projectCode: result.topic.projectCode,
                    moduleCode: result.topic.moduleCode,
                    topicSlug: result.topic.topicSlug,
                    query,
                    includeArchived,
                  })}
                  className="group rounded-xl border border-slate-200 bg-white p-4 shadow-xs transition hover:border-indigo-300 hover:shadow-sm"
                >
                  <div className="flex items-center justify-between gap-2 text-xs text-slate-500">
                    <span>{result.projectName} / {result.moduleName}</span>
                    {result.isArchived && (
                      <span className="rounded bg-amber-100 px-1.5 py-0.5 font-semibold text-amber-800">
                        Archived
                      </span>
                    )}
                  </div>
                  <h3 className="mt-1 text-base font-bold text-slate-900 group-hover:text-indigo-700">
                    {result.topic.title}
                  </h3>
                  <p className="mt-1 text-sm text-slate-600">{result.topic.summary}</p>
                </Link>
              ))}
            </div>
          )}
        </section>
      )}

      <section aria-label="Registered projects" className="space-y-4">
        <div className="flex items-center justify-between">
          <h2 className="text-lg font-bold text-slate-900">
            Registered Projects ({filteredProjects.length})
          </h2>
          {includeArchived && (
            <span className="inline-flex items-center gap-1 rounded-full bg-amber-50 px-2.5 py-1 text-xs font-semibold text-amber-800">
              <Archive className="h-3.5 w-3.5" />
              Including archived projects
            </span>
          )}
        </div>

        {filteredProjects.length === 0 ? (
          <div className="rounded-xl border border-slate-200 bg-white p-6 text-sm text-slate-600">
            No registered projects match "{query}".
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
            {filteredProjects.map((project) => {
              const topicCount = content.listTopicsByProject(project.projectCode).length;
              const isArchived = project.status === 'ARCHIVED';

              return (
                <Link
                  key={project.projectCode}
                  to={buildHelpPath({ projectCode: project.projectCode, query, includeArchived })}
                  className="group flex flex-col rounded-xl border border-slate-200 bg-white p-5 shadow-xs transition hover:border-indigo-300 hover:shadow-md"
                >
                  <div className="flex items-start justify-between gap-3">
                    <span className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-lg ${isArchived ? 'bg-amber-100 text-amber-800' : 'bg-indigo-50 text-indigo-700'}`}>
                      {isArchived ? <Archive className="h-5 w-5" /> : <FolderKanban className="h-5 w-5" />}
                    </span>
                    <span
                      className={`rounded-full px-2.5 py-0.5 text-xs font-semibold ${
                        isArchived
                          ? 'bg-amber-100 text-amber-800'
                          : 'bg-emerald-50 text-emerald-700'
                      }`}
                    >
                      {project.status}
                    </span>
                  </div>

                  <h3 className="mt-4 text-base font-bold text-slate-900 group-hover:text-indigo-700">
                    {project.name}
                  </h3>
                  <p className="mt-1 text-xs font-mono text-slate-400">{project.projectCode}</p>
                  <p className="mt-2 flex-1 text-sm text-slate-600">{project.description}</p>

                  <div className="mt-4 flex items-center justify-between border-t border-slate-100 pt-3 text-xs font-medium text-slate-500">
                    <span>
                      {project.modules.length} {project.modules.length === 1 ? 'module' : 'modules'} · {topicCount} {topicCount === 1 ? 'topic' : 'topics'}
                    </span>
                    <span className="inline-flex items-center gap-1 text-indigo-600 group-hover:translate-x-0.5 transition">
                      Explore <ArrowRight className="h-3.5 w-3.5" />
                    </span>
                  </div>
                </Link>
              );
            })}
          </div>
        )}
      </section>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <section aria-label="Recently updated documentation" className="rounded-xl border border-slate-200 bg-white p-5 shadow-xs">
          <div className="mb-4 flex items-center gap-2">
            <Clock className="h-4 w-4 text-indigo-600" />
            <h2 className="text-base font-bold text-slate-900">Recently Updated Documentation</h2>
          </div>
          <ul className="divide-y divide-slate-100">
            {recentlyUpdated.map((topic) => (
              <li key={`${topic.projectCode}-${topic.moduleCode}-${topic.topicSlug}`} className="py-3 first:pt-0 last:pb-0">
                <Link
                  to={buildHelpPath({
                    projectCode: topic.projectCode,
                    moduleCode: topic.moduleCode,
                    topicSlug: topic.topicSlug,
                    includeArchived,
                  })}
                  className="group block"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-sm font-semibold text-slate-900 group-hover:text-indigo-700">
                      {topic.title}
                    </span>
                    <span className="shrink-0 text-xs text-slate-400">{topic.updatedAt}</span>
                  </div>
                  <p className="mt-0.5 text-xs text-slate-500">
                    {topic.projectCode} / {topic.moduleCode} · v{topic.contentVersion}
                  </p>
                </Link>
              </li>
            ))}
          </ul>
        </section>

        <section aria-label="Quick links" className="rounded-xl border border-slate-200 bg-white p-5 shadow-xs">
          <div className="mb-4 flex items-center gap-2">
            <Compass className="h-4 w-4 text-indigo-600" />
            <h2 className="text-base font-bold text-slate-900">Quick Links</h2>
          </div>
          <ul className="space-y-2.5">
            {quickLinks.map((link) => (
              <li key={`${link.projectCode}-${link.moduleCode}-${link.topicSlug}`}>
                <Link
                  to={buildHelpPath({
                    projectCode: link.projectCode,
                    moduleCode: link.moduleCode,
                    topicSlug: link.topicSlug,
                    anchor: link.anchor,
                    includeArchived,
                  })}
                  className="group flex items-center justify-between gap-3 rounded-lg border border-slate-100 bg-slate-50/70 p-3 transition hover:border-indigo-200 hover:bg-indigo-50/40"
                >
                  <div>
                    <span className="block text-sm font-semibold text-slate-900 group-hover:text-indigo-700">
                      {link.label}
                    </span>
                    <span className="block text-xs text-slate-600">{link.description}</span>
                  </div>
                  <ArrowRight className="h-4 w-4 shrink-0 text-slate-400 group-hover:text-indigo-600" />
                </Link>
              </li>
            ))}
          </ul>
        </section>
      </div>
    </div>
  );
}
