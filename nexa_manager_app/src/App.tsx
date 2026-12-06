import { Navigate, Route, Routes } from 'react-router-dom';
import { ProtectedRoute } from './core/auth/ProtectedRoute';
import { LoginPage } from './features/auth/LoginPage';
import { DashboardLayout } from './components/layout/DashboardLayout';
import { DashboardPage } from './features/dashboard/DashboardPage';
import { PlaceholderPage } from './features/dashboard/PlaceholderPage';
import { ApplicationsPage } from './features/applications/ApplicationsPage';
import { ApplicationDetailPage } from './features/applications/ApplicationDetailPage';
import { SubscriptionsPage } from './features/subscriptions/SubscriptionsPage';
import { ApprovalCenterPage } from './features/approvals/ApprovalCenterPage';
import { SalesRequestsPage } from './features/salesRequests/SalesRequestsPage';
import { TenantsPage } from './features/tenants/TenantsPage';
import { RbacAuditPage } from './features/rbac/RbacAuditPage';
import { LookupsPage } from './features/lookups/LookupsPage';
import { SubscriberRegistrationPage } from './features/onboarding/SubscriberRegistrationPage';

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route element={<ProtectedRoute />}>
        <Route element={<DashboardLayout />}>
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route path="/onboarding" element={<SubscriberRegistrationPage />} />
          <Route path="/applications" element={<ApplicationsPage />} />
          <Route path="/application-lookups" element={<LookupsPage />} />
          <Route path="/applications/:id" element={<ApplicationDetailPage />} />
          <Route path="/subscriptions" element={<SubscriptionsPage />} />
          <Route path="/tenants" element={<TenantsPage />} />
          <Route path="/users" element={<PlaceholderPage title="Users" />} />
          <Route path="/approvals" element={<ApprovalCenterPage />} />
          <Route path="/sales-requests" element={<SalesRequestsPage />} />
          <Route path="/permissions" element={<RbacAuditPage />} />
          <Route path="/audit" element={<RbacAuditPage />} />
        </Route>
      </Route>
      <Route path="*" element={<Navigate to="/login" replace />} />
    </Routes>
  );
}
