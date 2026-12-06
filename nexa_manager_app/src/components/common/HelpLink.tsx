import { Button } from '@mui/material';
import { HelpOutlined } from '@mui/icons-material';
import { buildHelpUrl, type ContextualHelpTarget } from '../../core/help/helpUrlBuilder';

interface HelpLinkProps extends ContextualHelpTarget {
  label?: string;
  size?: 'small' | 'medium';
  originOverride?: string;
}

export function HelpLink({
  label = 'Help',
  size = 'small',
  originOverride,
  projectCode,
  moduleCode,
  topicSlug,
  query,
  anchor,
}: HelpLinkProps) {
  const href = buildHelpUrl({ projectCode, moduleCode, topicSlug, query, anchor }, originOverride);

  return (
    <Button
      component="a"
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      size={size}
      variant="outlined"
      startIcon={<HelpOutlined />}
    >
      {label}
    </Button>
  );
}
