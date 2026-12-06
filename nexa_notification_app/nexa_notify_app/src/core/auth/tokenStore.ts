/**
 * In-memory session token store.
 * Security rule: NEVER persist refresh tokens or access tokens to localStorage/sessionStorage or URLs.
 */
export interface NotifySessionUser {
  userId: string;
  tenantId: string;
  roles: string[];
  permissions: string[];
  isAdmin: boolean;
  email?: string;
}

type Listener = () => void;

export class InMemoryTokenStore {
  private accessToken: string | null = null;
  private tenantId = 'default';
  private email?: string;
  private readonly listeners = new Set<Listener>();

  getAccessToken(): string | null {
    return this.accessToken;
  }

  getTenantId(): string {
    return this.tenantId;
  }

  setTenantId(tenantId: string): void {
    this.tenantId = tenantId.trim() || 'default';
    this.emit();
  }

  setSession(accessToken: string, tenantId?: string, email?: string): void {
    this.accessToken = accessToken;
    if (tenantId) this.tenantId = tenantId;
    if (email) this.email = email;
    this.emit();
  }

  clear(): void {
    this.accessToken = null;
    this.email = undefined;
    this.emit();
  }

  subscribe(listener: Listener): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  getUser(): NotifySessionUser | null {
    if (!this.accessToken) return null;
    try {
      const encoded = this.accessToken.split('.')[1];
      if (!encoded) return null;
      const base64 = encoded.replace(/-/g, '+').replace(/_/g, '/');
      const json = atob(base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '='));
      const payload = JSON.parse(json) as Record<string, unknown>;
      const split = (v: unknown) => (typeof v === 'string' ? v.split(/\s+/).filter(Boolean) : []);
      const roles = split(payload.roles);
      const permissions = split(payload.permissions);
      const userId = typeof payload.sub === 'string' ? payload.sub : '';
      if (!userId) return null;
      const claimTenant = typeof payload.tenantId === 'string' ? payload.tenantId : this.tenantId;
      const isAdmin = roles.some((r) => /ADMIN|OWNER/i.test(r)) || permissions.some((p) => p.startsWith('NOTIFY_'));
      return { userId, tenantId: claimTenant, roles, permissions, isAdmin, email: this.email };
    } catch {
      return null;
    }
  }

  private emit(): void {
    for (const listener of this.listeners) listener();
  }
}
