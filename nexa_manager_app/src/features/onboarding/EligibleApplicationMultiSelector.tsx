import { Box, Checkbox, FormControlLabel, MenuItem, Paper, Stack, TextField, Typography } from '@mui/material';
import type { ApplicationSelectionInput, EligibleApplication } from './onboardingTypes';

interface EligibleApplicationMultiSelectorProps {
  applications: EligibleApplication[];
  selected: ApplicationSelectionInput[];
  onChange: (next: ApplicationSelectionInput[]) => void;
  isLoading?: boolean;
}

export function EligibleApplicationMultiSelector({
  applications,
  selected,
  onChange,
  isLoading,
}: EligibleApplicationMultiSelectorProps) {
  const selectedMap = new Map(selected.map((item) => [item.applicationId, item]));

  const toggleApplication = (app: EligibleApplication, checked: boolean) => {
    if (checked) {
      onChange([
        ...selected.filter((item) => item.applicationId !== app.id),
        {
          applicationId: app.id,
          packageId: app.packages[0]?.id,
        },
      ]);
    } else {
      onChange(selected.filter((item) => item.applicationId !== app.id));
    }
  };

  const updatePackage = (applicationId: string, packageId: string) => {
    onChange(
      selected.map((item) =>
        item.applicationId === applicationId ? { ...item, packageId: packageId || undefined } : item,
      ),
    );
  };

  if (isLoading) {
    return <Typography color="text.secondary">Loading eligible applications...</Typography>;
  }

  if (applications.length === 0) {
    return <Typography color="text.secondary">No eligible applications are currently available.</Typography>;
  }

  return (
    <Stack spacing={1.5}>
      {applications.map((app) => {
        const current = selectedMap.get(app.id);
        const isChecked = Boolean(current);

        return (
          <Paper key={app.id} variant="outlined" sx={{ p: 1.5 }}>
            <Box sx={{ display: 'flex', flexDirection: { xs: 'column', sm: 'row' }, justifyContent: 'space-between', alignItems: { xs: 'flex-start', sm: 'center' }, gap: 1.5 }}>
              <Box>
                <FormControlLabel
                  control={
                    <Checkbox
                      checked={isChecked}
                      onChange={(_, checked) => toggleApplication(app, checked)}
                    />
                  }
                  label={
                    <Box>
                      <Typography sx={{ fontWeight: 700 }}>{app.name}</Typography>
                      <Typography variant="caption" color="text.secondary">
                        {app.code}{app.description ? ` · ${app.description}` : ''}
                      </Typography>
                    </Box>
                  }
                />
              </Box>
              {isChecked && app.packages.length > 0 && (
                <TextField
                  select
                  size="small"
                  label="Package"
                  value={current?.packageId ?? app.packages[0]?.id ?? ''}
                  onChange={(event) => updatePackage(app.id, event.target.value)}
                  sx={{ minWidth: 220 }}
                >
                  {app.packages.map((pkg) => (
                    <MenuItem key={pkg.id} value={pkg.id}>
                      {pkg.packageName} ({pkg.tier})
                    </MenuItem>
                  ))}
                </TextField>
              )}
            </Box>
          </Paper>
        );
      })}
    </Stack>
  );
}
