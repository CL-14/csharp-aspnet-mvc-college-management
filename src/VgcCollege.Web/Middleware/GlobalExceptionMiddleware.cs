namespace VgcCollege.Web.Middleware;

/// Catches any unhandled exception in the pipeline, logs the full details
/// server-side, and returns a user-friendly error response.
///
/// This prevents raw exception messages and stack traces from leaking to
/// the browser in production.
///
/// In Development the exception is re-thrown after logging, so ASP.NET Core's
/// developer exception page (registered automatically, outside this middleware)
/// can still show the stack trace.
///
/// Placed first in our pipeline so it wraps everything else.
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionMiddleware(RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            // Log the full exception with stack trace server-side
            _logger.LogError(ex,
                "Unhandled exception for {Method} {Path} by {User}",
                context.Request.Method,
                context.Request.Path,
                context.User?.Identity?.Name ?? "anonymous");

            // Let the developer exception page show the details locally
            if (_env.IsDevelopment()) throw;

            await HandleExceptionAsync(context);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context)
    {
        // If the response has already started, the status and headers can't change
        if (context.Response.HasStarted)
        {
            _logger.LogWarning("Response already started, cannot send an error response");
            return;
        }

        // For AJAX/API requests return JSON, for normal page requests go to the error page.
        // The message is deliberately generic: exception details never reach the client.
        if (context.Request.Headers.Accept.ToString().Contains("application/json"))
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred." });
        }
        else
        {
            context.Response.Redirect("/Home/Error");
        }
    }
}
