export interface ReleaseRecord {
  id: string;
  applicationId: string;
  version: string;
  plannedReleaseDate?: string | null;
  actualReleaseDate?: string | null;
  status: 'PLANNED' | 'DEVELOPMENT' | 'TESTING' | 'READY' | 'RELEASED' | 'ROLLED_BACK' | 'CANCELLED';
  description?: string | null;
  releaseNotes?: string | null;
  createdByUserId: string;
  createdAt: string;
  updatedAt: string;
  environment: string;
  isPublic: boolean;
}

export interface CreateReleaseRequest {
  version: string;
  plannedReleaseDate?: string | null;
  description?: string;
  releaseNotes?: string;
}

export interface UpdateReleaseRequest {
  plannedReleaseDate?: string | null;
  status?: ReleaseRecord['status'];
  description?: string;
  releaseNotes?: string;
}
