import { useEffect, useState } from 'react';
import { useHelpServices } from '../core/di/container';
import type { HelpProjectDefinition } from '../core/registry/registryTypes';

export function useHelpProjects(includeArchived: boolean): HelpProjectDefinition[] {
  const { registry } = useHelpServices();
  const [version, setVersion] = useState(0);

  useEffect(() => {
    return registry.subscribe(() => setVersion((current) => current + 1));
  }, [registry]);

  // version forces recalculation when remote registry sync updates the store
  void version;
  return registry.getProjects({ includeArchived });
}
