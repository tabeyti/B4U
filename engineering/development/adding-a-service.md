# Adding a New Service

This guide walks through creating a new service in B4U.

## Overview

Services contain business logic and are injected into ViewModels via Splat DI. All services follow the interface/implementation pattern.

## Step-by-Step

### 1. Create the Interface

Create `IYourService.cs` in `src/B4U/Services/Base/`:

```csharp
namespace B4U.Services.Base;

public interface IYourService
{
    Task<SomeResult> DoSomethingAsync(string input);
    void Configure(SomeOptions options);
}
```

### 2. Create the Implementation

Create `YourService.cs` in `src/B4U/Services/`:

```csharp
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

public class YourService : IYourService
{
    private readonly ILogger _logger;
    private readonly IPerforceService _perforceService;
    
    public YourService(ILogger logger, IPerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }
    
    public async Task<SomeResult> DoSomethingAsync(string input)
    {
        _logger.Debug("DoSomethingAsync called with {Input}", input);
        
        try
        {
            // Implementation
            return new SomeResult();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to do something");
            throw;
        }
    }
    
    public void Configure(SomeOptions options)
    {
        // Implementation
    }
}
```

### 3. Register the Service

In `App.axaml.cs`, add to `RegisterServices()`:

```csharp
SplatRegistrations.RegisterLazySingleton<IYourService, YourService>();
```

### 4. Inject into Consumers

In ViewModels or other services:

```csharp
public class SomeViewModel : ViewModelBase
{
    private readonly IYourService _yourService;
    
    public SomeViewModel(IYourService yourService)
    {
        _yourService = yourService;
    }
}
```

## Best Practices

### Logging

Always inject `ILogger` and log important operations:

```csharp
_logger.Debug("Operation started");
_logger.Information("Completed {Count} items", count);
_logger.Warning("Unexpected state: {State}", state);
_logger.Error(ex, "Operation failed");
```

### Error Handling

- Log errors before rethrowing
- Use specific exception types when appropriate
- Consider returning result types for expected failures

### Async Operations

- Prefer `async Task` over `async void`
- Use `ConfigureAwait(false)` in library code
- Wrap long operations with cancellation token support

## Checklist

- [ ] Interface in `Services/Base/`
- [ ] Implementation in `Services/`
- [ ] Registered as lazy singleton
- [ ] ILogger injected for logging
- [ ] Dependencies injected via constructor
- [ ] Async methods return `Task` or `Task<T>`
