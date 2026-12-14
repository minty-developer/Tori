using System.Net.WebSockets;

public class ErrorLoggingMiddleware(ILogger<ErrorLoggingMiddleware> logger, RequestDelegate next)
{
    private readonly ILogger<ErrorLoggingMiddleware> _logger = logger;
    private readonly RequestDelegate _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        } catch (WebSocketException ex)
        {
            _logger.LogError(exception: ex, message: "인터넷 통신 에러가 발생했습니다.");
        } catch (HttpRequestException ex)
        {
            _logger.LogError(exception: ex, message: "통신 중 에러가 발생했습니다.");
        }
    }
}