export interface HelpUserSession {
  accessToken: string;
  userId: string;
  email: string;
  displayName?: string | null;
}

export interface IHelpAuthService {
  getSession(): HelpUserSession | null;
  getSessionNotice(): string | null;
  login(email: string, password: string): Promise<HelpUserSession>;
  logout(): Promise<void>;
  handleUnauthorized(message?: string): void;
  subscribe(listener: () => void): () => void;
}

const SESSION_STORAGE_KEY = 'nexa_help_session';

function readStoredSession(): HelpUserSession | null {
  if (typeof window === 'undefined' || typeof window.sessionStorage === 'undefined') {
    return null;
  }
  try {
    const raw = window.sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<HelpUserSession>;
    if (!parsed.accessToken || !parsed.userId || !parsed.email) {
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
      return null;
    }
    return {
      accessToken: parsed.accessToken,
      userId: parsed.userId,
      email: parsed.email,
      displayName: parsed.displayName ?? null,
    };
  } catch {
    return null;
  }
}

function writeStoredSession(session: HelpUserSession | null): void {
  if (typeof window === 'undefined' || typeof window.sessionStorage === 'undefined') {
    return;
  }
  try {
    if (!session) {
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
    } else {
      // Store only short-lived access token & non-sensitive display metadata in sessionStorage (never refresh tokens).
      window.sessionStorage.setItem(
        SESSION_STORAGE_KEY,
        JSON.stringify({
          accessToken: session.accessToken,
          userId: session.userId,
          email: session.email,
          displayName: session.displayName ?? null,
        }),
      );
    }
  } catch {
    // Ignore storage quota errors in restricted browsers.
  }
}

export class HttpHelpAuthService implements IHelpAuthService {
  private readonly apiBaseUrl: string;
  private session: HelpUserSession | null;
  private notice: string | null = null;
  private readonly listeners = new Set<() => void>();

  constructor(apiBaseUrl: string, initialSession?: HelpUserSession | null) {
    this.apiBaseUrl = apiBaseUrl.trim().replace(/\/+$/, '');
    this.session = initialSession !== undefined ? initialSession : readStoredSession();
  }

  getSession(): HelpUserSession | null {
    return this.session;
  }

  getSessionNotice(): string | null {
    return this.notice;
  }

  async login(email: string, password: string): Promise<HelpUserSession> {
    const response = await fetch(`${this.apiBaseUrl}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
      body: JSON.stringify({
        email: email.trim(),
        password,
        applicationCode: 'NEX-IDENTITY',
      }),
    });

    const payload = (await response.json().catch(() => ({}))) as {
      data?: {
        id?: string;
        userId?: string;
        email?: string;
        displayName?: string | null;
        accessToken?: string;
      };
      error?: { message?: string; code?: string };
    };

    if (!response.ok || !payload.data?.accessToken) {
      throw new Error(payload.error?.message || 'Invalid email or password.');
    }

    const nextSession: HelpUserSession = {
      accessToken: payload.data.accessToken,
      userId: payload.data.id || payload.data.userId || email.trim(),
      email: payload.data.email || email.trim(),
      displayName: payload.data.displayName ?? null,
    };

    this.session = nextSession;
    this.notice = null;
    writeStoredSession(nextSession);
    this.notify();
    return nextSession;
  }

  async logout(): Promise<void> {
    const token = this.session?.accessToken;
    this.session = null;
    this.notice = null;
    writeStoredSession(null);
    this.notify();

    if (token && this.apiBaseUrl) {
      try {
        await fetch(`${this.apiBaseUrl}/api/auth/logout`, {
          method: 'POST',
          headers: {
            Authorization: `Bearer ${token}`,
            Accept: 'application/json',
          },
        });
      } catch {
        // Best-effort server logout
      }
    }
  }

  handleUnauthorized(message = 'Your session expired. Please sign in again to access help documentation.'): void {
    this.session = null;
    this.notice = message;
    writeStoredSession(null);
    this.notify();
  }

  subscribe(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  private notify(): void {
    for (const listener of this.listeners) {
      listener();
    }
  }
}
