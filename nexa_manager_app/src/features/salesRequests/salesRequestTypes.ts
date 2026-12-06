export type SalesRequestStatus =
  | 'NEW'
  | 'IN_REVIEW'
  | 'NEEDS_INFORMATION'
  | 'QUALIFIED'
  | 'CONVERTED'
  | 'REJECTED'
  | 'CLOSED';

export type CustomerRelationship = 'UNKNOWN' | 'PROSPECT' | 'EXISTING_CUSTOMER';

export interface SalesRequestRecord {
  id: string;
  requestNumber: string;
  applicationId: string;
  applicationCode: string;
  applicationName: string;
  packageId: string;
  packageCode: string;
  packageName: string;
  billingCycle: string;
  pricingModel?: string | null;
  requestedSeats: number;
  quotedPrice?: number | null;
  currency: string;
  customerMode: string;
  accountType: string;
  businessName?: string | null;
  contactName?: string | null;
  contactEmail: string;
  contactPhone?: string | null;
  contactDetails?: string | null;
  notes?: string | null;
  source: string;
  customerRelationship: CustomerRelationship | string;
  verifiedUserId?: string | null;
  verifiedUserDisplayName?: string | null;
  verifiedSubscriberId?: string | null;
  verifiedTenantId?: string | null;
  verifiedTenantName?: string | null;
  suggestedSubscriberId?: string | null;
  suggestedTenantId?: string | null;
  status: SalesRequestStatus | string;
  assignedToUserId?: string | null;
  assignedToDisplayName?: string | null;
  internalNotes?: string | null;
  lastContactedAt?: string | null;
  nextFollowUpAt?: string | null;
  rejectionReason?: string | null;
  convertedSubscriberId?: string | null;
  convertedTenantId?: string | null;
  convertedAccessRequestId?: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface SalesRequestAuditEntry {
  id: string;
  entityType: string;
  entityId: string;
  action: string;
  previousStatus?: string | null;
  newStatus: string;
  actorUserId: string;
  actorDisplayName?: string | null;
  comments?: string | null;
  createdAt: string;
}

export interface SalesRequestDetailRecord {
  request: SalesRequestRecord;
  auditHistory: SalesRequestAuditEntry[];
}

export interface SalesRequestListFilter {
  q?: string;
  status?: string;
  relationship?: string;
  accountType?: string;
  applicationId?: string;
  assignedToUserId?: string;
  source?: string;
  page?: number;
  pageSize?: number;
}

export interface SalesRequestPagedResult {
  items: SalesRequestRecord[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
