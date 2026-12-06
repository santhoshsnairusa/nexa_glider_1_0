import { runtimeConfig } from '../config/runtimeConfig';
import { TokenManager } from '../auth/tokenManager';
import { createHttpClient } from '../http/createHttpClient';
import { AuthService, type IAuthService } from '../../features/auth/authService';
import { ApplicationService, type IApplicationService } from '../../features/applications/applicationService';
import { ReleaseService, type IReleaseService } from '../../features/releases/releaseService';
import { FeatureService, type IFeatureService } from '../../features/features/featureService';
import { PackageService, type IPackageService } from '../../features/packages/packageService';
import { SubscriptionService, type ISubscriptionService } from '../../features/subscriptions/subscriptionService';
import { ApprovalService, type IApprovalService } from '../../features/approvals/approvalService';
import { TenantService, type ITenantService } from '../../features/tenants/tenantService';
import { RbacService, type IRbacService } from '../../features/rbac/rbacService';
import { LookupService, type ILookupService } from '../../features/lookups/lookupService';
import { UserDirectoryService, type IUserDirectoryService } from '../../features/users/userDirectoryService';
import { OnboardingService, type IOnboardingService } from '../../features/onboarding/onboardingService';
import { SalesRequestService, type ISalesRequestService } from '../../features/salesRequests/salesRequestService';
import { DashboardContextService, type IDashboardContextService } from '../../features/dashboard/dashboardContextService';

class ServiceContainer {
  readonly tokens = new TokenManager();
  readonly authHttp = createHttpClient(runtimeConfig.authServiceUrl, this.tokens);
  readonly appHttp = createHttpClient(runtimeConfig.appServiceUrl, this.tokens);
  readonly appManagerHttp = createHttpClient(runtimeConfig.appManagerUrl, this.tokens);
  readonly auth: IAuthService = new AuthService(this.authHttp, this.tokens);
  readonly applications: IApplicationService = new ApplicationService(this.appHttp);
  readonly lookups: ILookupService = new LookupService(this.authHttp);
  readonly users: IUserDirectoryService = new UserDirectoryService(this.authHttp);
  readonly releases: IReleaseService = new ReleaseService(this.appHttp);
  readonly features: IFeatureService = new FeatureService(this.appHttp);
  readonly packages: IPackageService = new PackageService(this.appHttp);
  readonly subscriptions: ISubscriptionService = new SubscriptionService(this.appHttp);
  readonly approvals: IApprovalService = new ApprovalService(this.appHttp);
  readonly onboarding: IOnboardingService = new OnboardingService(this.appHttp);
  readonly salesRequests: ISalesRequestService = new SalesRequestService(this.appHttp);
  readonly dashboardContext: IDashboardContextService = new DashboardContextService(this.appHttp);
  readonly tenants: ITenantService = new TenantService(this.authHttp);
  readonly rbac: IRbacService = new RbacService(this.authHttp);
}

export const container = new ServiceContainer();
