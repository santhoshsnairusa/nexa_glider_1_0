import { useEffect, useMemo, useState } from 'react'
import {
  Activity,
  ChevronDown,
  Copy,
  KeyRound,
  LayoutDashboard,
  LogOut,
  Menu,
  MoreHorizontal,
  Plus,
  Search,
  ShieldCheck,
  UserCheck,
  UserRound,
  UserX,
  Users,
  X,
} from 'lucide-react'
import './App.css'
import { expireRejectedSession } from './session'
import { HelpLink } from './help/HelpLink'

const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5080'

function apiFetch(path, options = {}) {
  const token = localStorage.getItem('nexa_access_token')
  return fetch(`${API_BASE}${path}`, {
    ...options,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...(options.headers || {}),
    },
  }).then(async (response) => {
    const body = await response.json().catch(() => ({}))
    if (path !== '/api/auth/login') {
      expireRejectedSession(response.status, token, localStorage, () => {
        window.dispatchEvent(new Event('nexa:session-expired'))
      })
    }
    if (!response.ok) throw new Error(body.error?.message || body.error?.code || 'Request failed')
    return body
  })
}

const ALLOWLISTED_AUTH_BRANDS = {
  nexa: { eyebrow: 'NexaAware', title: 'Identity administration', accent: '#0d2144', surface: '#ffffff', bg: '#eef4fc' },
  ocean: { eyebrow: 'Nexa Partner', title: 'Customer sign in', accent: '#0b4f6c', surface: '#ffffff', bg: '#e8f5fa' },
  slate: { eyebrow: 'Nexa Enterprise', title: 'Account sign in', accent: '#1e293b', surface: '#ffffff', bg: '#f1f5f9' },
  emerald: { eyebrow: 'Nexa Cloud', title: 'Customer sign in', accent: '#065f46', surface: '#ffffff', bg: '#ecfdf5' },
}

function resolveSupportedAuthBrand() {
  if (typeof window === 'undefined') return ALLOWLISTED_AUTH_BRANDS.nexa
  const key = (new URLSearchParams(window.location.search).get('brand') || '').trim().toLowerCase()
  return ALLOWLISTED_AUTH_BRANDS[key] || ALLOWLISTED_AUTH_BRANDS.nexa
}

function Login({ onLogin, sessionNotice }) {
  const brand = useMemo(() => resolveSupportedAuthBrand(), [])
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const [showPassword, setShowPassword] = useState(false)

  async function submit(event) {
    event.preventDefault()
    setLoading(true)
    setError('')
    try {
      const body = await apiFetch('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password, applicationCode: 'NEX-IDENTITY' }),
      })
      localStorage.setItem('nexa_access_token', body.data.accessToken)
      localStorage.setItem('nexa_refresh_token', body.data.refreshToken || '')
      localStorage.setItem('nexa_refresh_token_id', body.data.refreshTokenId || '')
      onLogin(body.data)
    } catch (requestError) {
      setError(requestError.message)
    } finally {
      setLoading(false)
    }
  }

  return (
    <main className="login-shell" style={{ backgroundColor: brand.bg }}>
      <section className="login-panel" style={{ backgroundColor: brand.surface }}>
        <div className="brand-mark" style={{ backgroundColor: brand.accent, color: '#ffffff' }}><ShieldCheck size={28} /></div>
        <div>
          <p className="eyebrow">{brand.eyebrow}</p>
          <h1>{brand.title}</h1>
          <p className="login-copy">Sign in to continue.</p>
        </div>
        <form className="login-form" onSubmit={submit}>
          <label>
            Email address
            <input type="email" value={email} onChange={(event) => setEmail(event.target.value)} required />
          </label>
          <label>
            Password
            <div className="password-field">
              <input type={showPassword ? 'text' : 'password'} value={password} onChange={(event) => setPassword(event.target.value)} required />
              <button type="button" className="password-toggle" onClick={() => setShowPassword((visible) => !visible)} aria-label={showPassword ? 'Hide password' : 'Show password'}>
                {showPassword ? 'Hide' : 'Show'}
              </button>
            </div>
          </label>
          {(error || sessionNotice) && <div className="error-banner">{error || sessionNotice}</div>}
          <button className="primary-button" type="submit" disabled={loading}>{loading ? 'Signing in...' : 'Sign in'}</button>
        </form>
      </section>
    </main>
  )
}

function Modal({ title, children, onClose, wide = false }) {
  return (
    <div className="modal-backdrop" role="presentation" onMouseDown={(event) => event.target === event.currentTarget && onClose()}>
      <section className={`modal ${wide ? 'modal-wide' : ''}`} role="dialog" aria-modal="true">
        <header className="modal-header">
          <h2>{title}</h2>
          <button className="icon-button" type="button" onClick={onClose} aria-label="Close"><X size={18} /></button>
        </header>
        {children}
      </section>
    </div>
  )
}

function App() {
  const [session, setSession] = useState(() => localStorage.getItem('nexa_access_token'))
  const [sessionNotice, setSessionNotice] = useState('')
  const [users, setUsers] = useState([])
  const [filter, setFilter] = useState('ALL')
  const [search, setSearch] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [mobileNav, setMobileNav] = useState(false)
  const [modal, setModal] = useState(null)
  const [selectedUser, setSelectedUser] = useState(null)
  const [toast, setToast] = useState('')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [totalCount, setTotalCount] = useState(0)

  const filteredUsers = useMemo(() => {
    const term = search.trim().toLowerCase()
    return users.filter((user) => {
      const statusMatch = filter === 'ALL' || (filter === 'ACTIVE' ? user.status === 'ACTIVE' : ['DISABLED', 'SUSPENDED', 'LOCKED'].includes(user.status))
      const termMatch = !term || `${user.email} ${user.displayName || ''} ${user.userNumber || ''}`.toLowerCase().includes(term)
      return statusMatch && termMatch
    })
  }, [users, filter, search])

  async function loadUsers(status) {
    setLoading(true)
    setError('')
    try {
      const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
      if (status && status !== 'ALL') params.set('status', status)
      if (search.trim()) params.set('query', search.trim())
      const body = await apiFetch(`/api/auth/users/search?${params}`)
      setUsers(body.data?.items || [])
      setTotalCount(body.data?.totalCount || 0)
    } catch (requestError) {
      setError(requestError.message)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    const handleExpiredSession = () => {
      setSessionNotice('Your session has expired. Please sign in again.')
      setSession(null)
    }
    window.addEventListener('nexa:session-expired', handleExpiredSession)
    return () => window.removeEventListener('nexa:session-expired', handleExpiredSession)
  }, [])

  useEffect(() => {
    if (session) loadUsers(filter)
  }, [session])

  useEffect(() => {
    if (!session) return
    const timer = window.setTimeout(() => loadUsers(filter), 250)
    return () => window.clearTimeout(timer)
  }, [search, filter, page, pageSize])

  function logout() {
    localStorage.removeItem('nexa_access_token')
    localStorage.removeItem('nexa_refresh_token')
    localStorage.removeItem('nexa_refresh_token_id')
    setSession(null)
  }

  async function createUser(payload) {
    const body = await apiFetch('/api/auth/users', { method: 'POST', body: JSON.stringify(payload) })
    setModal({ type: 'password', password: body.data.initialPassword, email: body.data.email })
    await loadUsers(filter)
  }

  async function editUser(payload) {
    await apiFetch(`/api/auth/users/${selectedUser.id}`, { method: 'PATCH', body: JSON.stringify({
      firstName: payload.firstName,
      lastName: payload.lastName,
      displayName: payload.displayName,
      profileImageUrl: payload.profileImageUrl,
    }) })
    await apiFetch(`/api/auth/users/${selectedUser.id}/status`, { method: 'PATCH', body: JSON.stringify({ status: payload.status }) })

    if (payload.roleId) {
      const assignments = await apiFetch(`/api/auth/users/${selectedUser.id}/roles`)
      for (const assignment of assignments.data || []) {
        await apiFetch(`/api/auth/users/${selectedUser.id}/roles/${assignment.id}`, { method: 'DELETE', body: JSON.stringify({ reason: 'Role changed through NexaAuth app' }) })
      }
      const role = payload.role
      await apiFetch(`/api/auth/users/${selectedUser.id}/roles`, {
        method: 'POST',
        body: JSON.stringify({
          roleId: payload.roleId,
          scopeType: role?.scope,
          tenantId: null,
          subscriptionId: null,
          applicationId: role?.scope === 'APPLICATION' ? role.applicationId : null,
          effectiveAt: null,
          expiresAt: null,
          reason: 'Role changed through NexaAuth app',
        }),
      })
    }

    setToast('User details updated')
    setModal(null)
    await loadUsers(filter)
  }

  async function setStatus(user, status) {
    await apiFetch(`/api/auth/users/${user.id}/status`, { method: 'PATCH', body: JSON.stringify({ status }) })
    setToast(status === 'ACTIVE' ? 'User activated' : 'User disabled')
    await loadUsers(filter)
  }

  async function openUserEditor(user) {
    setLoading(true)
    try {
      const [profile, assignments, roleResponse] = await Promise.all([
        apiFetch(`/api/auth/users/${user.id}`),
        apiFetch(`/api/auth/users/${user.id}/roles`),
        apiFetch('/api/auth/roles'),
      ])
      setSelectedUser({
        ...profile.data,
        ...user,
        assignments: assignments.data || [],
        availableRoles: roleResponse.data || [],
      })
      setModal({ type: 'edit' })
    } catch (requestError) {
      setError(requestError.message)
    } finally {
      setLoading(false)
    }
  }

  async function resetPassword(user) {
    const body = await apiFetch(`/api/auth/users/${user.id}/reset-password`, { method: 'POST', body: '{}' })
    setModal({ type: 'password', password: body.data.password, email: user.email })
  }

  if (!session) return <Login sessionNotice={sessionNotice} onLogin={() => {
    setSessionNotice('')
    setSession(localStorage.getItem('nexa_access_token'))
  }} />

  const counts = {
    all: users.length,
    active: users.filter((user) => user.status === 'ACTIVE').length,
    disabled: users.filter((user) => ['DISABLED', 'SUSPENDED', 'LOCKED'].includes(user.status)).length,
  }

  return (
    <div className="app-shell">
      <aside className={`sidebar ${mobileNav ? 'sidebar-open' : ''}`}>
        <div className="sidebar-brand">
          <div className="brand-mark small"><ShieldCheck size={20} /></div>
          <div><strong>NexaAuth</strong><span>Identity console</span></div>
          <button className="icon-button sidebar-close" type="button" onClick={() => setMobileNav(false)}><X size={18} /></button>
        </div>
        <nav>
          <button className="nav-item active" type="button"><LayoutDashboard size={18} />Overview</button>
          <button className="nav-item" type="button"><Users size={18} />Users</button>
        </nav>
        <div className="sidebar-footer">
          <HelpLink projectCode="nexa-auth" moduleCode="users" topicSlug="user-management" label="Help documentation" className="nav-item" />
          <button className="nav-item" type="button" onClick={logout}><LogOut size={18} />Sign out</button>
        </div>
      </aside>
      {mobileNav && <button className="nav-backdrop" type="button" aria-label="Close navigation" onClick={() => setMobileNav(false)} />}

      <main className="main-area">
        <header className="topbar">
          <button className="icon-button menu-button" type="button" onClick={() => setMobileNav(true)} aria-label="Open navigation"><Menu size={20} /></button>
          <div>
            <p className="eyebrow">User administration</p>
            <h1>Users</h1>
          </div>
          <button className="primary-button compact" type="button" onClick={() => setModal({ type: 'create' })}><Plus size={17} />New user</button>
        </header>

        <section className="content">
          <div className="metrics-grid">
            <MetricCard icon={Users} label="All users" value={counts.all} tone="blue" />
            <MetricCard icon={UserCheck} label="Active" value={counts.active} tone="green" />
            <MetricCard icon={UserX} label="Disabled" value={counts.disabled} tone="red" />
          </div>

          <section className="table-card">
            <div className="table-toolbar">
              <div className="filter-tabs" role="tablist">
                {[['ALL', 'All users'], ['ACTIVE', 'Active'], ['DISABLED', 'Disabled']].map(([value, label]) => (
                  <button key={value} className={filter === value ? 'filter-tab active' : 'filter-tab'} type="button" onClick={() => setFilter(value)}>{label}</button>
                ))}
              </div>
              <div className="search-box"><Search size={16} /><input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="Search users" /></div>
            </div>

            {error && <div className="error-banner table-error">{error}</div>}
            <div className="table-wrap">
              <table>
                <thead><tr><th>User</th><th>User ID</th><th>Role</th><th>Status</th><th>Last login</th><th><span className="sr-only">Actions</span></th></tr></thead>
                <tbody>
                  {loading ? (
                    <tr><td colSpan="6" className="empty-state">Loading users...</td></tr>
                  ) : filteredUsers.length === 0 ? (
                    <tr><td colSpan="6" className="empty-state">No users found</td></tr>
                  ) : filteredUsers.map((user) => (
                    <tr key={user.id}>
                      <td><div className="user-cell"><span className="avatar">{(user.displayName || user.email).slice(0, 2).toUpperCase()}</span><div><strong>{user.displayName || 'Pending profile'}</strong><span>{user.email}</span></div></div></td>
                      <td><code className="user-number">{user.userNumber}</code></td>
                      <td><div className="role-list">{(user.roles || []).length ? (user.roles || []).map((role) => <span className="role-chip" key={role}>{role}</span>) : <span className="muted-value">No role</span>}</div></td>
                      <td><StatusBadge status={user.status} /></td>
                      <td>{user.lastLoginAt ? new Date(user.lastLoginAt).toLocaleString() : 'Never'}</td>
                      <td>
                        <div className="row-actions">
                          <button className="icon-button" type="button" title="Edit user" onClick={() => { setSelectedUser(user); setModal({ type: 'edit' }) }}><UserRound size={16} /></button>
                          <button className="icon-button" type="button" title="Generate password" onClick={() => resetPassword(user)}><KeyRound size={16} /></button>
                          {user.status === 'ACTIVE' ? (
                            <button className="icon-button danger" type="button" title="Disable user" onClick={() => setStatus(user, 'DISABLED')}><UserX size={16} /></button>
                          ) : (
                            <button className="icon-button success" type="button" title="Activate user" onClick={() => setStatus(user, 'ACTIVE')}><UserCheck size={16} /></button>
                          )}
                          <button className="icon-button" type="button" title="Edit user details" onClick={() => openUserEditor(user)}><MoreHorizontal size={16} /></button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="pagination-bar">
              <span>{totalCount ? `Showing ${(page - 1) * pageSize + 1}-${Math.min(page * pageSize, totalCount)} of ${totalCount}` : '0 users'}</span>
              <div className="pagination-actions">
                <select value={pageSize} onChange={(event) => { setPageSize(Number(event.target.value)); setPage(1) }} aria-label="Rows per page">
                  <option value="10">10 / page</option>
                  <option value="20">20 / page</option>
                  <option value="50">50 / page</option>
                  <option value="100">100 / page</option>
                </select>
                <button className="secondary-button" type="button" disabled={page <= 1} onClick={() => setPage((current) => Math.max(1, current - 1))}>Previous</button>
                <strong>Page {page} of {Math.max(1, Math.ceil(totalCount / pageSize))}</strong>
                <button className="secondary-button" type="button" disabled={page >= Math.ceil(totalCount / pageSize)} onClick={() => setPage((current) => current + 1)}>Next</button>
              </div>
            </div>
          </section>
        </section>
      </main>

      {modal?.type === 'create' && <CreateUserModal onClose={() => setModal(null)} onSubmit={createUser} />}
      {modal?.type === 'edit' && <EditUserModal user={selectedUser} onClose={() => setModal(null)} onSubmit={editUser} />}
      {modal?.type === 'password' && <PasswordModal email={modal.email} password={modal.password} onClose={() => setModal(null)} />}
      {toast && <button className="toast" type="button" onClick={() => setToast('')}><Activity size={16} />{toast}</button>}
    </div>
  )
}

function MetricCard({ icon: Icon, label, value, tone }) {
  return <article className="metric-card"><div className={`metric-icon ${tone}`}><Icon size={20} /></div><div><span>{label}</span><strong>{value}</strong></div></article>
}

function StatusBadge({ status }) {
  const active = status === 'ACTIVE'
  return <span className={active ? 'status-badge active' : 'status-badge inactive'}><span />{active ? 'Active' : status.charAt(0) + status.slice(1).toLowerCase()}</span>
}

function GeneratePassword() {
  const upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ'
  const lower = 'abcdefghijkmnopqrstuvwxyz'
  const digits = '23456789'
  const symbols = '@#$%'
  const all = upper + lower + digits + symbols
  const random = (text) => text[crypto.getRandomValues(new Uint32Array(1))[0] % text.length]
  const chars = [random(upper), random(lower), random(digits), random(symbols)]
  while (chars.length < 16) chars.push(random(all))
  for (let i = chars.length - 1; i > 0; i--) {
    const j = crypto.getRandomValues(new Uint32Array(1))[0] % (i + 1)
    ;[chars[i], chars[j]] = [chars[j], chars[i]]
  }
  return chars.join('')
}

function CreateUserModal({ onClose, onSubmit }) {
  const [form, setForm] = useState({ email: '', firstName: '', lastName: '', displayName: '', password: '', retypePassword: '', generatePassword: true })
  const [showPassword, setShowPassword] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  function update(field, value) { setForm((current) => ({ ...current, [field]: value })) }
  function toggleGeneratePassword() {
    setForm((current) => {
      const generatePassword = !current.generatePassword
      return generatePassword
        ? { ...current, generatePassword, password: '', retypePassword: '' }
        : { ...current, generatePassword }
    })
  }
  async function submit(event) {
    event.preventDefault()
    setLoading(true)
    setError('')
    try {
      if (!form.generatePassword) {
        if (form.password.length < 8) throw new Error('Password must be at least 8 characters')
        if (form.password !== form.retypePassword) throw new Error('Passwords do not match')
      }
      const password = form.generatePassword ? undefined : form.password
      await onSubmit({
        email: form.email,
        firstName: form.firstName,
        lastName: form.lastName,
        displayName: form.displayName || `${form.firstName} ${form.lastName}`.trim(),
        ...(password ? { password } : {}),
      })
    } catch (requestError) { setError(requestError.message) } finally { setLoading(false) }
  }
  return <Modal title="Create user" onClose={onClose}><form className="modal-form" onSubmit={submit}>
    <div className="form-grid"><label>First name<input value={form.firstName} onChange={(event) => update('firstName', event.target.value)} required /></label><label>Last name<input value={form.lastName} onChange={(event) => update('lastName', event.target.value)} required /></label></div>
    <label>Display name<input value={form.displayName} onChange={(event) => update('displayName', event.target.value)} placeholder="Optional" /></label>
    <label>Email address<input type="email" value={form.email} onChange={(event) => update('email', event.target.value)} required /></label>
    <label className="check-row"><input type="checkbox" checked={form.generatePassword} onChange={toggleGeneratePassword} /> Generate password automatically</label>
    {!form.generatePassword && <>
      <label>Password
        <div className="password-field"><input type={showPassword ? 'text' : 'password'} value={form.password} onChange={(event) => update('password', event.target.value)} minLength={8} required /><button type="button" className="password-toggle" onClick={() => setShowPassword((visible) => !visible)}>{showPassword ? 'Hide' : 'Show'}</button></div>
      </label>
      <label>Retype password
        <div className="password-field"><input type={showPassword ? 'text' : 'password'} value={form.retypePassword} onChange={(event) => update('retypePassword', event.target.value)} minLength={8} required /><button type="button" className="password-toggle" onClick={() => setShowPassword((visible) => !visible)}>{showPassword ? 'Hide' : 'Show'}</button></div>
      </label>
    </>}
    {error && <div className="error-banner">{error}</div>}
    <footer className="modal-footer"><button className="secondary-button" type="button" onClick={onClose}>Cancel</button><button className="primary-button" type="submit" disabled={loading}>{loading ? 'Creating...' : 'Create & generate password'}</button></footer>
  </form></Modal>
}

function EditUserModal({ user, onClose, onSubmit }) {
  const [form, setForm] = useState({ firstName: '', lastName: '', displayName: user?.displayName || '', profileImageUrl: '', status: user?.status || 'ACTIVE', roleId: '' })
  const [roles, setRoles] = useState([])
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    Promise.all([
      apiFetch(`/api/auth/users/${user.id}`),
      apiFetch('/api/auth/roles'),
      apiFetch(`/api/auth/users/${user.id}/roles`),
    ]).then(([profileResponse, roleResponse, assignmentResponse]) => {
      const profile = profileResponse.data
      setRoles(roleResponse.data || [])
      const currentRoleId = assignmentResponse.data?.[0]?.roleId || ''
      setForm((current) => ({
        ...current,
        firstName: profile.firstName || '',
        lastName: profile.lastName || '',
        displayName: profile.displayName || '',
        profileImageUrl: profile.profileImageUrl || '',
        status: profile.status || 'ACTIVE',
        roleId: currentRoleId,
      }))
    }).catch(() => {})
  }, [user?.id])

  async function submit(event) {
    event.preventDefault()
    setLoading(true)
    try {
      const role = roles.find((item) => item.id === form.roleId)
      await onSubmit({ ...form, role })
    } finally {
      setLoading(false)
    }
  }
  return <Modal title="Edit user" onClose={onClose}><form className="modal-form" onSubmit={submit}>
    <div className="form-grid"><label>First name<input value={form.firstName} onChange={(event) => setForm({ ...form, firstName: event.target.value })} /></label><label>Last name<input value={form.lastName} onChange={(event) => setForm({ ...form, lastName: event.target.value })} /></label></div>
    <label>Display name<input value={form.displayName} onChange={(event) => setForm({ ...form, displayName: event.target.value })} /></label>
    <label>Profile image URL<input value={form.profileImageUrl} onChange={(event) => setForm({ ...form, profileImageUrl: event.target.value })} /></label>
    <div className="form-grid">
      <label>Account status<select value={form.status} onChange={(event) => setForm({ ...form, status: event.target.value })}><option value="ACTIVE">Active</option><option value="DISABLED">Disabled</option><option value="SUSPENDED">Suspended</option><option value="LOCKED">Locked</option><option value="PENDING">Pending</option></select></label>
      <label>User role<select value={form.roleId} onChange={(event) => setForm({ ...form, roleId: event.target.value })}><option value="">No role change</option>{roles.map((role) => <option key={role.id} value={role.id}>{role.name} ({role.scope})</option>)}</select></label>
    </div>
    <footer className="modal-footer"><button className="secondary-button" type="button" onClick={onClose}>Cancel</button><button className="primary-button" type="submit" disabled={loading}>{loading ? 'Saving...' : 'Save changes'}</button></footer>
  </form></Modal>
}

function PasswordModal({ email, password, onClose }) {
  async function copyPassword() { await navigator.clipboard.writeText(password) }
  return <Modal title="Generated password" onClose={onClose}><div className="password-result"><p>This password is shown once. Copy it and share it securely.</p><label>Account<strong>{email}</strong></label><div className="password-copy"><code>{password}</code><button className="icon-button" type="button" onClick={copyPassword} aria-label="Copy password"><Copy size={17} /></button></div><footer className="modal-footer"><button className="primary-button" type="button" onClick={onClose}>Done</button></footer></div></Modal>
}

export default App
