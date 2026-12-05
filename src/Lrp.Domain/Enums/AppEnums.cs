namespace Lrp.Domain.Enums;

public static class UserRoles
{
    public const string PlatformAdmin = "platform_admin";
    public const string AgencyAdmin = "agency_admin";
    public const string AgencyUser = "agency_user";
}

public static class UserStatuses
{
    public const string PendingPhoneVerification = "pending_phone_verification";
    public const string Active = "active";
    public const string Suspended = "suspended";
    public const string Deactivated = "deactivated";
}

public static class GeographicLevels
{
    public const string Lga = "lga";
    public const string Ward = "ward";
    public const string Street = "street";
}

public static class AuditActions
{
    public const string UserRegistered = "user.registered";
    public const string PhoneVerified = "user.phone_verified";
    public const string LoginSuccess = "auth.login_success";
    public const string LoginFailure = "auth.login_failure";
    public const string TokenRefreshed = "auth.token_refreshed";
    public const string Logout = "auth.logout";
    public const string PlatformAdminAccess = "auth.platform_admin_access";
    public const string AnalyticsQuery = "analytics.query";
    public const string AnalyticsUnsupported = "analytics.unsupported";
    public const string DashboardView = "dashboard.view";
    public const string WhatsAppLinked = "whatsapp.linked";
    public const string WhatsAppQuery = "whatsapp.query";
    public const string ForecastView = "analytics.forecast_view";
    public const string AnomalyView = "analytics.anomaly_view";
    public const string PayeProfileIssued = "paye.profile_issued";
    public const string ChatMessage = "chat.message";
}

public static class AnalyticsResultKinds
{
    public const string Result = "result";
    public const string Clarification = "clarification";
    public const string Unsupported = "unsupported";
}

public static class DataSourceKinds
{
    public const string Reporting = "reporting";
    public const string Ebs = "ebs";
    public const string Import = "import";
    public const string Derived = "derived";
}
