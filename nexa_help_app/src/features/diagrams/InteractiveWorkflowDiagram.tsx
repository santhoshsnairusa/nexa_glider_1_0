import { useState } from 'react';
import { ArrowRight, CheckCircle2, Info, ShieldCheck } from 'lucide-react';
import type { WorkflowDiagramDefinition } from './workflowDiagrams';

interface InteractiveWorkflowDiagramProps {
  diagram: WorkflowDiagramDefinition;
}

export function InteractiveWorkflowDiagram({ diagram }: InteractiveWorkflowDiagramProps) {
  const [selectedStepId, setSelectedStepId] = useState<string>(diagram.steps[0]?.id ?? '');
  const [hoveredStepId, setHoveredStepId] = useState<string | null>(null);

  const activeStep = diagram.steps.find((step) => step.id === selectedStepId) ?? diagram.steps[0];

  if (!activeStep) {
    return null;
  }

  return (
    <section
      aria-label={diagram.title}
      className="rounded-xl border border-slate-200 bg-white p-5 shadow-xs"
    >
      <div className="mb-4 flex items-start justify-between gap-3">
        <div>
          <h3 className="text-base font-bold text-slate-900">{diagram.title}</h3>
          <p className="text-sm text-slate-600">{diagram.description}</p>
        </div>
        <span className="inline-flex items-center gap-1 rounded-full bg-indigo-50 px-2.5 py-1 text-xs font-medium text-indigo-700">
          <Info className="h-3.5 w-3.5" />
          Interactive workflow
        </span>
      </div>

      <div className="flex flex-col gap-3 lg:flex-row lg:items-center">
        {diagram.steps.map((step, index) => {
          const isSelected = step.id === activeStep.id;
          const isHovered = hoveredStepId === step.id;

          return (
            <div key={step.id} className="relative flex flex-1 items-center gap-2">
              <button
                type="button"
                onClick={() => setSelectedStepId(step.id)}
                onMouseEnter={() => setHoveredStepId(step.id)}
                onMouseLeave={() => setHoveredStepId(null)}
                onFocus={() => setHoveredStepId(step.id)}
                onBlur={() => setHoveredStepId(null)}
                aria-pressed={isSelected}
                title={step.shortTooltip}
                className={`w-full rounded-lg border px-3.5 py-3 text-left transition ${
                  isSelected
                    ? 'border-indigo-600 bg-indigo-50/80 text-indigo-950 ring-2 ring-indigo-200'
                    : 'border-slate-200 bg-slate-50/70 text-slate-800 hover:border-indigo-300 hover:bg-white'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="text-sm font-semibold">{step.label}</span>
                  {isSelected && <CheckCircle2 className="h-4 w-4 shrink-0 text-indigo-600" />}
                </div>
                <p className="mt-1 text-xs text-slate-600">{step.shortTooltip}</p>
              </button>

              {isHovered && (
                <div
                  role="tooltip"
                  className="pointer-events-none absolute -top-11 left-1/2 z-20 w-max max-w-xs -translate-x-1/2 rounded-md bg-slate-900 px-2.5 py-1.5 text-xs text-white shadow-md"
                >
                  {step.statusTransition}
                </div>
              )}

              {index < diagram.steps.length - 1 && (
                <ArrowRight className="hidden h-4 w-4 shrink-0 text-slate-400 lg:block" aria-hidden="true" />
              )}
            </div>
          );
        })}
      </div>

      <div
        data-testid="workflow-step-details"
        className="mt-4 rounded-lg border border-indigo-100 bg-slate-50 p-4"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h4 className="text-sm font-bold text-slate-900">{activeStep.label}</h4>
          <code className="rounded bg-slate-200/80 px-2 py-0.5 text-xs font-medium text-slate-800">
            {activeStep.apiEndpoint}
          </code>
        </div>
        <dl className="mt-3 grid grid-cols-1 gap-3 text-sm sm:grid-cols-2">
          <div>
            <dt className="flex items-center gap-1 text-xs font-semibold uppercase tracking-wide text-slate-500">
              <ShieldCheck className="h-3.5 w-3.5 text-indigo-600" />
              Authorized Role (Informational)
            </dt>
            <dd className="mt-0.5 font-medium text-slate-800">{activeStep.actorRole}</dd>
          </div>
          <div>
            <dt className="text-xs font-semibold uppercase tracking-wide text-slate-500">Status Transition</dt>
            <dd className="mt-0.5 font-medium text-slate-800">{activeStep.statusTransition}</dd>
          </div>
        </dl>
        <p className="mt-3 text-sm text-slate-700">{activeStep.validationNotes}</p>
      </div>
    </section>
  );
}
