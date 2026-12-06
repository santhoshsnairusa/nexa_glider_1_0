import { CircleHelp } from 'lucide-react'
import { buildHelpUrl } from './helpUrlBuilder'

export function HelpLink({ projectCode, moduleCode, topicSlug, query, anchor, label = 'Help', className = 'secondary-button' }) {
  const href = buildHelpUrl({ projectCode, moduleCode, topicSlug, query, anchor })
  return (
    <a className={className} href={href} target="_blank" rel="noopener noreferrer">
      <CircleHelp size={16} />
      {label}
    </a>
  )
}
