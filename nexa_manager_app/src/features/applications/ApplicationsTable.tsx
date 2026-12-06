import { Chip, IconButton, Table, TableBody, TableCell, TableHead, TableRow, Tooltip, Typography } from '@mui/material';
import { Edit, OpenInNew } from '@mui/icons-material';
import type { ApplicationRecord } from './applicationTypes';

export function ApplicationsTable({ applications, onEdit, onManage }: { applications: ApplicationRecord[]; onEdit: (application: ApplicationRecord) => void; onManage: (application: ApplicationRecord) => void }) {
  return (
    <Table>
      <TableHead>
        <TableRow>
          <TableCell>Application</TableCell>
          <TableCell>Code</TableCell>
          <TableCell>Type</TableCell>
          <TableCell>Status</TableCell>
          <TableCell>Publication</TableCell>
          <TableCell align="right">Action</TableCell>
        </TableRow>
      </TableHead>
      <TableBody>
        {applications.map((application) => (
          <TableRow key={application.id} hover>
            <TableCell>
              <Typography variant="body2" sx={{ fontWeight: 700 }}>{application.name}</Typography>
              <Typography variant="caption" color="text.secondary">{application.shortDescription || application.description || 'No description'}</Typography>
            </TableCell>
            <TableCell>{application.code}</TableCell>
            <TableCell>{application.type || 'PROJECT'}</TableCell>
            <TableCell><Chip size="small" label={application.status} /></TableCell>
            <TableCell><Chip size="small" variant="outlined" label={application.publicationStatus || 'DRAFT'} /></TableCell>
            <TableCell align="right">
              <Tooltip title="Edit application"><IconButton size="small" onClick={() => onEdit(application)}><Edit /></IconButton></Tooltip>
              <Tooltip title="Manage releases and features"><IconButton size="small" onClick={() => onManage(application)}><OpenInNew /></IconButton></Tooltip>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
