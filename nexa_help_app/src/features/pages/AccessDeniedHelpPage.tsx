import { ShieldOff } from 'lucide-react';
import { Link } from 'react-router-dom';

interface AccessDeniedHelpPageProps {
  projectCode?: string;
}

export function AccessDeniedHelpPage({ projectCode }: AccessDeniedHelpPageProps) {
  return (
    <div className="mx-auto max-w-xl rounded-2xl border border-rose-200 bg-white p-8 text-center shadow-xs">
      <div className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-rose-50 text-rose-600">
        <ShieldOff className="h-6 w-6" />
      </div>
      <h1 className="mt-4 text-xl font-extrabold text-slate-900">Application Help Access Restricted</h1>
      <p className="mt-2 text-sm text-slate-600">
        {projectCode
          ? `Your account is not currently authorized for application "${projectCode}".`
          : 'Your account is not authorized to view help documentation for this application.'}{' '}
        Help documentation is available only to authorized users of the corresponding application.
      </p>
      <div className="mt-6 flex justify-center">
        <Link
          to="/"
          className="inline-flex items-center rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white transition hover:bg-indigo-700"
        >
          Back to Help Home
        </Link>
      </div>
    </div>
  );
}
