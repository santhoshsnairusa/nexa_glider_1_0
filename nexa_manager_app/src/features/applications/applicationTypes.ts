export interface ApplicationRecord {
  id: string;
  code: string;
  name: string;
  description?: string | null;
  shortDescription?: string | null;
  url?: string | null;
  logo?: string | null;
  type?: string | null;
  category?: string | null;
  applicationCategoryId?: string | null;
  applicationTypeId?: string | null;
  initiativeTypeId?: string | null;
  status: string;
  publicationStatus?: string;
  isPubliclyVisible?: boolean;
  ownerId: string;
  ownerEmail?: string | null;
  ownerDisplayName?: string | null;
  ownerFirstName?: string | null;
  ownerLastName?: string | null;
  createdBy?: string;
  updatedBy?: string;
  createdAt?: string;
  updatedAt?: string;
}

export interface CreateApplicationRequest {
  name: string;
  type?: string;
  category?: string;
  applicationCategoryId?: string;
  applicationTypeId?: string;
  initiativeTypeId?: string;
  description?: string;
  shortDescription?: string;
  url?: string;
  logo?: string;
  ownerId?: string;
  status?: 'DRAFT' | 'ACTIVE';
}

export interface ApplicationUserRecord {
  id: string;
  applicationId: string;
  nexaAuthUserId: string;
  createdBy?: string;
  createdAt?: string;
  updatedAt?: string;
  email?: string | null;
  displayName?: string | null;
  firstName?: string | null;
  lastName?: string | null;
  userNumber?: string | null;
}

export interface UpdateApplicationRequest {
  name?: string;
  type?: string;
  category?: string;
  applicationCategoryId?: string;
  applicationTypeId?: string;
  initiativeTypeId?: string;
  shortDescription?: string;
  description?: string;
  url?: string;
  logo?: string;
  ownerId?: string;
  status?: 'DRAFT' | 'ACTIVE' | 'PUBLISHED' | 'SUSPENDED' | 'DISABLED' | 'RETIRED' | 'ARCHIVED' | string;
  isPubliclyVisible?: boolean;
  publicationStatus?: 'DRAFT' | 'IN_REVIEW' | 'PUBLISHED' | 'UNPUBLISHED' | 'ARCHIVED';
  userIds?: string[];
}
