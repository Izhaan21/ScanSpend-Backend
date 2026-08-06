using System.Net;
using System.Text.Json;

namespace ExpenseTrackerAPI.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;
        private readonly IHostEnvironment _env;

        // Constructor
        // RequestDelegate _next points to the next piece of code (middleware) in the pipeline
        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env; // Allows us to see if we are in Development or Production mode
        }

        // InvokeAsync is called automatically on every single incoming HTTP request
        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                // Let the request proceed to the controllers
                await _next(context);
            }
            catch (Exception ex)
            {
                // If ANY crash/exception happens in our controller or database, it lands here!
                _logger.LogError(ex, "An unhandled exception occurred: {Message}", ex.Message);
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            context.Response.ContentType = "application/json";
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError; // Status 500

            // Create a clean JSON response object
            var response = new
            {
                StatusCode = context.Response.StatusCode,
                Message = "An internal server error occurred. Please try again later.",
                // Only show the technical details if we are developing on our local machine (not in production!)
                Details = _env.IsDevelopment() ? exception.Message : null
            };

            // Convert C# object to JSON string
            var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            var json = JsonSerializer.Serialize(response, options);

            await context.Response.WriteAsync(json);
        }
    }
}
