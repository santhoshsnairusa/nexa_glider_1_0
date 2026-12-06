import { Archive, BookOpen, FolderKanban } from 'lucide-react';
import { NavLink } from 'react-router-dom';
import { useHelpServices } from '../core/di/container';
import { buildHelpPath } from '../core/routing/helpUrlBuilder';
import type { HelpProjectDefinition } from '../core/registry/registryTypes';

interface HelpSidebarProps {
  projects: HelpProjectDefinition[];
  includeArchived: boolean;
  onNavigate?: () => void;
}

export function HelpSidebar({ projects, includeArchived, onNavigate }: HelpSidebarProps) {
  const { content } = useHelpServices();

  return (
    <aside aria-label="Help navigation" className="flex h-full flex-col gap-4 p-4">
      <NavLink
        to={buildHelpPath({ includeArchived })}
        end
        onClick={onNavigate}
        className={({ isActive }) =>
          `flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm font-semibold transition ${
            isActive ? 'bg-indigo-600 text-white' : 'text-slate-700 hover:bg-slate-100'
          }`
        }
      >
        <BookOpen className="h-4 w-4" />
        Help Home
      </NavLink>

      <div className="space-y-4 overflow-y-auto">
        {projects.map((project) => {
          const isArchived = project.status === 'ARCHIVED';
          return (
            <div key={project.projectCode} className="space-y-1">
              <NavLink
                to={buildHelpPath({ projectCode: project.projectCode, includeArchived })}
                end
                onClick={onNavigate}
                className={({ isActive }) =>
                  `flex items-center justify-between gap-2 rounded-lg px-3 py-1.5 text-xs font-bold uppercase tracking-wide transition ${
                    isActive ? 'bg-indigo-50 text-indigo-700' : 'text-slate-500 hover:bg-slate-100 hover:text-slate-900'
                  }`
                }
              >
                <span className="flex items-center gap-1.5 truncate">
                  {isArchived ? <Archive className="h-3.5 w-3.5 shrink-0" /> : <FolderKanban className="h-3.5 w-3.5 shrink-0" />}
                  <span className="truncate">{project.name}</span>
                </span>
                {isArchived && (
                  <span className="rounded bg-amber-100 px-1.5 py-0.5 text-[10px] font-semibold text-amber-800">
                    Archived
                  </span>
                )}
              </NavLink>

              <ul className="space-y-0.5 pl-2">
                {project.modules.map((mod) => {
                  const topicCount = content.listTopicsByModule(project.projectCode, mod.moduleCode).length;
                  return (
                    <li key={`${project.projectCode}-${mod.moduleCode}`}>
                      <NavLink
                        to={buildHelpPath({
                          projectCode: project.projectCode,
                          moduleCode: mod.moduleCode,
                          includeArchived,
                        })}
                        onClick={onNavigate}
                        className={({ isActive }) =>
                          `flex items-center justify-between rounded-md px-3 py-1.5 text-sm transition ${
                            isActive
                              ? 'bg-indigo-50 font-semibold text-indigo-700'
                              : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                          }`
                        }
                      >
                        <span className="truncate">{mod.name}</span>
                        <span className="ml-2 text-xs text-slate-400">{topicCount}</span>
                      </NavLink>
                    </li>
                  );
                })}
              </ul>
            </div>
          );
        })}
      </div>
    </aside>
  );
}
