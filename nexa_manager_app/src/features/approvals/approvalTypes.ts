export interface AccessRequestRecord {
  id: string;
  applicationId: string;
  tenantId: string;
  userId: string;
  requestedRole?: string | null;
  requestedStart: string;
  requestedEnd?: string | null;
  status: 'PENDING' | 'APPROVED' | 'REJECTED' | 'CANCELLED' | string;
  requestedAt: string;
  reviewedBy?: string | null;
  reviewedAt?: string | null;
  reviewNotes?: string | null;
}
