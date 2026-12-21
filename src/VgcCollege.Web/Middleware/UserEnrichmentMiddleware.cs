namespace VgcCollege.Web.Middleware;

/// <summary>
/// Enriches every log entry written during a request with the current user's
/// name and role, using a logging scope. Anything logged further down the
/// pipeline (controllers, EF Core, other middleware) carries these properties
/// automatically, without each call site having to add them.
///
/// Placed after UseAuthentication() so User.Identity is already populated.
/// Also stores the user's role in HttpContext.Items so views/controllers
/// can access it without an extra DB call.
/// </summary>
public class UserEnrichmentMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<UserEnrichmentMiddleware> _logger;

    public UserEnrichmentMiddleware(RequestDelegate next,
        ILogger<UserEnrichmentMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var userName = context.User?.Identity?.Name ?? "anonymous";
        var isAuth = context.User?.Identity?.IsAuthenticated ?? false;

        // Determine role from the claims already on the principal (no DB hit)
        var role = "none";
        if (isAuth)
        {
            if (context.User!.IsInRole("Administrator")) role = "Administrator";
            else if (context.User.IsInRole("Faculty")) role = "Faculty";
            else if (context.User.IsInRole("Student")) role = "Student";
        }

        // Store on Items so any controller/view can read it without DI
        context.Items["UserRole"] = role;

        // Every log entry inside this scope gets UserName and Role attached
        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["UserName"] = userName,
            ["Role"] = role
        }))
        {
            await _next(context);

            // Denied access is worth a log line of their own: it means someone tried
            // to reach data they don't own (e.g. faculty opening another course).
            // With Identity's cookie auth, Forbid() redirects to the AccessDenied page
            // instead of returning a bare 403, so both are checked.
            var denied = context.Response.StatusCode == StatusCodes.Status403Forbidden
                || context.Response.Headers.Location.ToString().Contains("/Account/AccessDenied");
            if (denied)
            {
                _logger.LogWarning(
                    "Access denied: {Method} {Path} by {UserName} [{Role}]",
                    context.Request.Method,
                    context.Request.Path,
                    userName,
                    role);
            }
        }
    }
}
