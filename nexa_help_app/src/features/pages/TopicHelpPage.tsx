import { useEffect } from 'react';
import { Calendar, Link2, Shield, Tag } from 'lucide-react';
import { Link, useLocation, useParams, useSearchParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/Breadcrumbs';
import { MarkdownArticle } from '../../components/MarkdownArticle';
import { useHelpServices } from '../../core/di/container';
import { buildHelpPath } from '../../core/routing/helpUrlBuilder';
import { InteractiveWorkflowDiagram } from '../diagrams/InteractiveWorkflowDiagram';
import { getWorkflowDiagram } from '../diagrams/workflowDiagrams';
import { useHelpProjects } from '../useHelpRegistry';
import { AccessDeniedHelpPage } from './AccessDeniedHelpPage';
import { NotFoundHelpPage } from './NotFoundHelpPage';

export function TopicHelpPage() {
  const { projectCode = '', moduleCode = '', topicSlug = '' } = useParams();
  const [searchParams] = useSearchParams();
  const location = useLocation();
  const { registry, content } = useHelpServices();

  const includeArchived = searchParams.get('archived') === 'true';

  useHelpProjects(true);
  const isAuthorized = registry.isProjectAuthorized(projectCode);
  const project = isAuthorized ? registry.getProject(projectCode, { includeArchived: true }) : undefined;
  const moduleDef = isAuthorized ? registry.getModule(projectCode, moduleCode, { includeArchived: true }) : undefined;
  const topic = isAuthorized ? content.getTopic(projectCode, moduleCode, topicSlug) : undefined;

  useEffect(() => {
    if (!isAuthorized || !location.hash) return;
    const targetId = location.hash.replace(/^#/, '');
    const element = document.getElementById(targetId);
    if (element && typeof element.scrollIntoView === 'function') {
      element.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }, [isAuthorized, location.hash, topicSlug]);

  if (!isAuthorized) {
    if (registry.isKnownProject(projectCode)) {
      return <AccessDeniedHelpPage projectCode={projectCode} />;
    }
    return (
      <NotFoundHelpPage
        title="Topic Not Found"
        message={`No documentation topic was found at /help/${projectCode}/${moduleCode}/${topicSlug}.`}
      />
    );
  }

  if (!project || !moduleDef || !topic) {
    return (
      <NotFoundHelpPage
        title="Topic Not Found"
        message={`No documentation topic was found at /help/${projectCode}/${moduleCode}/${topicSlug}.`}
      />
    );
  }

  const diagram = getWorkflowDiagram(topic.workflowDiagramId ?? moduleDef.workflowDiagramId);
  const related = topic.relatedTopics
    .filter((ref) => registry.isProjectAuthorized(ref.projectCode))
    .map((ref) => ({
      ref,
      resolved: content.getTopic(ref.projectCode, ref.moduleCode, ref.topicSlug),
    }))
    .filter((entry) => Boolean(entry.resolved));

  return (
    <div className="space-y-6">
      <Breadcrumbs
        items={[
          { label: 'Help Home', to: buildHelpPath({ includeArchived }) },
          { label: project.name, to: buildHelpPath({ projectCode: project.projectCode, includeArchived }) },
          {
            label: moduleDef.name,
            to: buildHelpPath({ projectCode: project.projectCode, moduleCode: moduleDef.moduleCode, includeArchived }),
          },
          { label: topic.title },
        ]}
      />

      <div className="grid grid-cols-1 gap-6 xl:grid-cols-[minmax(0,1fr)_240px]">
        <article className="space-y-6">
          <header className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <div className="flex flex-wrap items-center gap-2 text-xs text-slate-500">
              <span className="rounded bg-indigo-50 px-2 py-0.5 font-mono font-semibold text-indigo-700">
                v{topic.contentVersion}
              </span>
              <span className="inline-flex items-center gap-1">
                <Calendar className="h-3.5 w-3.5" />
                Updated {topic.updatedAt}
              </span>
            </div>

            <h1 className="mt-2 text-2xl font-extrabold tracking-tight text-slate-900 sm:text-3xl">
              {topic.title}
            </h1>
            <p className="mt-2 text-sm text-slate-600 sm:text-base">{topic.summary}</p>

            {topic.roles.length > 0 && (
              <div className="mt-4 flex flex-wrap items-center gap-1.5">
                <span className="inline-flex items-center gap-1 text-xs font-semibold text-slate-500">
                  <Shield className="h-3.5 w-3.5" />
                  Roles (informational):
                </span>
                {topic.roles.map((role) => (
                  <span key={role} className="rounded-full bg-indigo-50 px-2.5 py-0.5 text-xs font-semibold text-indigo-700">
                    {role}
                  </span>
                ))}
              </div>
            )}

            {topic.tags.length > 0 && (
              <div className="mt-3 flex flex-wrap items-center gap-1.5">
                <Tag className="h-3.5 w-3.5 text-slate-400" />
                {topic.tags.map((tag) => (
                  <span key={tag} className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-600">
                    #{tag}
                  </span>
                ))}
              </div>
            )}
          </header>

          {diagram && <InteractiveWorkflowDiagram diagram={diagram} />}

          <div className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
            <MarkdownArticle markdown={topic.body} />
          </div>

          {related.length > 0 && (
            <section aria-label="Related topics" className="rounded-xl border border-slate-200 bg-white p-6 shadow-xs">
              <div className="mb-3 flex items-center gap-2">
                <Link2 className="h-4 w-4 text-indigo-600" />
                <h2 className="text-base font-bold text-slate-900">Related Topics</h2>
              </div>
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                {related.map(({ ref, resolved }) => (
                  <Link
                    key={`${ref.projectCode}-${ref.moduleCode}-${ref.topicSlug}`}
                    to={buildHelpPath({
                      projectCode: ref.projectCode,
                      moduleCode: ref.moduleCode,
                      topicSlug: ref.topicSlug,
                      includeArchived,
                    })}
                    className="rounded-lg border border-slate-200 p-3.5 transition hover:border-indigo-300 hover:bg-indigo-50/30"
                  >
                    <span className="block text-sm font-bold text-slate-900">{resolved!.title}</span>
                    <span className="mt-1 block text-xs text-slate-600">{resolved!.summary}</span>
                  </Link>
                ))}
              </div>
            </section>
          )}
        </article>

        {topic.headings.length > 0 && (
          <aside aria-label="On this page" className="hidden xl:block">
            <div className="sticky top-24 rounded-xl border border-slate-200 bg-white p-4 shadow-xs">
              <p className="text-xs font-bold uppercase tracking-wide text-slate-500">On this page</p>
              <ul className="mt-3 space-y-1.5 text-sm">
                {topic.headings.map((heading) => (
                  <li key={heading.id} className={heading.level === 3 ? 'pl-3' : undefined}>
                    <a
                      href={`#${heading.id}`}
                      className="block text-slate-600 transition hover:text-indigo-700"
                    >
                      {heading.text}
                    </a>
                  </li>
                ))}
              </ul>
            </div>
          </aside>
        )}
      </div>
    </div>
  );
}
