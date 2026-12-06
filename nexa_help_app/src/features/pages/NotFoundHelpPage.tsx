import { AlertTriangle, ArrowLeft } from 'lucide-react';
import { Link } from 'react-router-dom';
import { buildHelpPath } from '../../core/routing/helpUrlBuilder';

interface NotFoundHelpPageProps {
  title?: string;
  message?: string;
}

export function NotFoundHelpPage({
  title = 'Help Page Not Found',
  message = 'The requested documentation route does not exist or may belong to an archived project.',
}: NotFoundHelpPageProps) {
  return (
    <div className="mx-auto max-w-xl rounded-2xl border border-slate-200 bg-white p-8 text-center shadow-xs">
      <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-amber-100 text-amber-700">
        <AlertTriangle className="h-6 w-6" />
      </div>
      <h1 className="mt-4 text-xl font-extrabold text-slate-900">{title}</h1>
      <p className="mt-2 text-sm text-slate-600">{message}</p>
      <div className="mt-6 flex flex-wrap justify-center gap-3">
        <Link
          to={buildHelpPath()}
          className="inline-flex items-center gap-1.5 rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white hover:bg-indigo-700"
        >
          <ArrowLeft className="h-4 w-4" />
          Back to Help Home
        </Link>
        <Link
          to={buildHelpPath({ includeArchived: true })}
          className="inline-flex items-center gap-1.5 rounded-lg border border-slate-200 bg-white px-4 py-2 text-sm font-semibold text-slate-700 hover:bg-slate-50"
        >
          Browse archived projects
        </Link>
      </div>
    </div>
  );
}
