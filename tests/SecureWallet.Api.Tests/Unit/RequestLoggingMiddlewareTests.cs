using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using SecureWallet.Api.Middleware;

namespace SecureWallet.Api.Tests.Unit;

public class RequestLoggingMiddlewareTests
{
    [Fact]
    public async Task LogsMethodPathStatusUserAndTraceId_ButNotQueryString()
    {
        var logger = new CapturingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }, logger);

        var context = new DefaultHttpContext { TraceIdentifier = "iz-123" };
        context.Request.Method = "GET";
        context.Request.Path = "/api/transfers/recipient";
        context.Request.QueryString = new QueryString("?query=ali@ornek.com");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "7") }, "test"));

        await middleware.InvokeAsync(context);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("GET /api/transfers/recipient -> 404", entry.Message);
        Assert.Contains("kullanıcı=7", entry.Message);
        Assert.Contains("iz=iz-123", entry.Message);
        Assert.DoesNotContain("ali@ornek.com", entry.Message); // sorgu dizesi loglanmaz
    }

    [Fact]
    public async Task AnonymousRequest_IsLoggedWithDash()
    {
        var logger = new CapturingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => Task.CompletedTask, logger);
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/auth/login";

        await middleware.InvokeAsync(context);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("kullanıcı=-", entry.Message);
    }

    [Fact]
    public async Task WhenNextThrows_RequestIsStillLogged_AndExceptionPropagates()
    {
        var logger = new CapturingLogger<RequestLoggingMiddleware>();
        var middleware = new RequestLoggingMiddleware(_ => throw new InvalidOperationException("boom"), logger);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/wallet";

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        Assert.Single(logger.Entries);
    }

    [Theory]
    [InlineData(200, "/api/wallet", LogLevel.Information)]
    [InlineData(201, "/api/auth/register", LogLevel.Information)]
    [InlineData(401, "/api/wallet", LogLevel.Warning)]
    [InlineData(422, "/api/wallet/withdraw", LogLevel.Warning)]
    [InlineData(500, "/api/wallet", LogLevel.Error)]
    [InlineData(200, "/health/ready", LogLevel.Debug)]
    [InlineData(503, "/health/ready", LogLevel.Error)] // sağlıksızsa susturulmaz
    public void LevelFor_MapsStatusCodes(int status, string path, LogLevel expected)
    {
        Assert.Equal(expected, RequestLoggingMiddleware.LevelFor(status, path));
    }

    /// <summary>Log kayıtlarını bellekte toplayan basit test logger'ı.</summary>
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
