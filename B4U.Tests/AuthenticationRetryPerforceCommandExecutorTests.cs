using B4U.Perforce.Execution;
using B4U.Perforce.Models;
using B4U.Perforce.Native;
using Serilog;

namespace B4U.Tests;

public sealed class AuthenticationRetryPerforceCommandExecutorTests
{
    [Theory]
    [InlineData("Your session has expired, please login again.")]
    [InlineData("P4PWD not set.")]
    [InlineData("Authentication required")]
    [InlineData("Password:")]
    [InlineData("Enter password:")]
    public async Task ExecuteAsync_RetriesWithTicketAfterAuthentication(string errorMessage)
    {
        var inner = new FailingThenSuccessfulExecutor(errorMessage);
        var executor = new AuthenticationRetryPerforceCommandExecutor(
            inner,
            new LoggerConfiguration().CreateLogger());
        int authenticationCount = 0;
        PerforceCommandRequest request = CreateRequest(() =>
        {
            authenticationCount++;
            return Task.FromResult(true);
        });

        PerforceCommandResult result = await executor.ExecuteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(1, authenticationCount);
        Assert.Equal(["stale-password", null], inner.Passwords);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsFailure_WhenAuthenticationIsCancelled()
    {
        var inner = new FailingThenSuccessfulExecutor("Your session has expired, please login again.");
        var executor = new AuthenticationRetryPerforceCommandExecutor(
            inner,
            new LoggerConfiguration().CreateLogger());
        PerforceCommandRequest request = CreateRequest(() => Task.FromResult(false));

        PerforceCommandResult result = await executor.ExecuteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("User cancelled password prompt.", result.ErrorOutput);
        Assert.Equal(["stale-password"], inner.Passwords);
    }

    [Fact]
    public async Task ExecuteAsync_RetriesWithTicketAfterAuthenticationFailureResult()
    {
        var inner = new FailingResultThenSuccessfulExecutor("Your session has expired, please login again.");
        var executor = new AuthenticationRetryPerforceCommandExecutor(
            inner,
            new LoggerConfiguration().CreateLogger());
        int authenticationCount = 0;
        PerforceCommandRequest request = CreateRequest(() =>
        {
            authenticationCount++;
            return Task.FromResult(true);
        });

        PerforceCommandResult result = await executor.ExecuteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(1, authenticationCount);
        Assert.Equal(["stale-password", null], inner.Passwords);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsFailure_WhenAuthenticationFailureResultIsCancelled()
    {
        var inner = new FailingResultThenSuccessfulExecutor("Your session has expired, please login again.");
        var executor = new AuthenticationRetryPerforceCommandExecutor(
            inner,
            new LoggerConfiguration().CreateLogger());
        PerforceCommandRequest request = CreateRequest(() => Task.FromResult(false));

        PerforceCommandResult result = await executor.ExecuteAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("User cancelled password prompt.", result.ErrorOutput);
        Assert.Equal(["stale-password"], inner.Passwords);
    }

    [Theory]
    [InlineData("TCP send failed. write: socket: WASAECONNRESET, An existing connection was forcibly closed by the remote host.")]
    [InlineData("write: socket: WSAECONNRESET")]
    [InlineData("read: socket: connection reset by peer")]
    public void IsRecoverableConnectionFailure_IdentifiesNativeTransportReset(string message)
    {
        Assert.True(NativePerforceCommandExecutor.IsRecoverableConnectionFailure(message));
    }

    [Fact]
    public void IsRecoverableConnectionFailure_DoesNotClassifyAuthenticationErrors()
    {
        Assert.False(NativePerforceCommandExecutor.IsRecoverableConnectionFailure("Your session has expired, please login again."));
    }

    private static PerforceCommandRequest CreateRequest(Func<Task<bool>> authenticateAsync) =>
        new()
        {
            CommandId = Guid.NewGuid(),
            Command = "changes",
            Args = ["-m", "10"],
            Connection = new PerforceConnectionSettings
            {
                Port = "ssl:perforce:1666",
                User = "test-user",
                Client = "test-client",
                Password = "stale-password"
            },
            Transport = PerforceCommandTransport.NativeJson,
            OutputMode = PerforceCommandOutputMode.TaggedJson,
            IsCancellable = true,
            MaxAuthRetries = 3,
            AuthenticateAsync = authenticateAsync
        };

    private sealed class FailingThenSuccessfulExecutor : IPerforceCommandExecutor
    {
        private readonly string _errorMessage;
        private int _calls;

        public List<string?> Passwords { get; } = [];

        public FailingThenSuccessfulExecutor(string errorMessage)
        {
            _errorMessage = errorMessage;
        }

        public Task<PerforceCommandResult> ExecuteAsync(
            PerforceCommandRequest request,
            CancellationToken cancellationToken = default)
        {
            Passwords.Add(request.Connection.Password);
            _calls++;
            if (_calls == 1)
            {
                throw new PerforceException(_errorMessage);
            }

            return Task.FromResult(new PerforceCommandResult
            {
                Success = true
            });
        }

        public bool TryCancel(Guid commandId) => false;
    }

    private sealed class FailingResultThenSuccessfulExecutor : IPerforceCommandExecutor
    {
        private readonly string _errorMessage;
        private int _calls;

        public List<string?> Passwords { get; } = [];

        public FailingResultThenSuccessfulExecutor(string errorMessage)
        {
            _errorMessage = errorMessage;
        }

        public Task<PerforceCommandResult> ExecuteAsync(
            PerforceCommandRequest request,
            CancellationToken cancellationToken = default)
        {
            Passwords.Add(request.Connection.Password);
            _calls++;
            return Task.FromResult(_calls == 1
                ? new PerforceCommandResult
                {
                    Success = false,
                    ErrorOutput = _errorMessage
                }
                : new PerforceCommandResult
                {
                    Success = true
                });
        }

        public bool TryCancel(Guid commandId) => false;
    }
}
