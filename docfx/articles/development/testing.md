# Testing Guide

This guide covers testing practices in B4U.

## Overview

B4Uuses xUnit for all tests. UI tests use Avalonia Headless.

## Test Projects

| Project | Purpose |
| --- | --- |
| `B4U.Tests/` | Unit and integration tests |

## Unit Testing ViewModels

```csharp
public class SomeViewModelTests
{
    [Fact]
    public void Property_WhenSet_RaisesPropertyChanged()
    {
        var vm = new SomeViewModel();
        var raised = false;
        vm.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(vm.SomeProperty))
                raised = true;
        };
        
        vm.SomeProperty = "new value";
        
        Assert.True(raised);
    }
    
    [Fact]
    public async Task Command_WhenExecuted_UpdatesState()
    {
        var mockService = new Mock<ISomeService>();
        mockService.Setup(s => s.GetDataAsync())
            .ReturnsAsync(new[] { "item1", "item2" });
        
        var vm = new SomeViewModel(mockService.Object);
        
        await vm.LoadCommand.Execute();
        
        Assert.Equal(2, vm.Items.Count);
    }
}
```

## Testing Services

```csharp
public class SomeServiceTests
{
    [Fact]
    public async Task DoSomething_WithValidInput_ReturnsExpectedResult()
    {
        var logger = new Mock<ILogger>();
        var service = new SomeService(logger.Object);
        
        var result = await service.DoSomethingAsync("input");
        
        Assert.NotNull(result);
        Assert.Equal("expected", result.Value);
    }
    
    [Fact]
    public async Task DoSomething_WithInvalidInput_ThrowsException()
    {
        var logger = new Mock<ILogger>();
        var service = new SomeService(logger.Object);
        
        await Assert.ThrowsAsync<ArgumentException>(
            () => service.DoSomethingAsync(null!));
    }
}
```

## UI Testing with Avalonia Headless

```csharp
public class SomeViewTests
{
    [Fact]
    public void View_WhenLoaded_DisplaysCorrectContent()
    {
        using var app = UnitTestApplication.Start(TestServices.StyledWindow);
        
        var vm = new SomeViewModel { Title = "Test" };
        var view = new SomeView { DataContext = vm };
        
        var window = new Window { Content = view };
        window.Show();
        
        var textBlock = view.FindControl<TextBlock>("TitleText");
        Assert.Equal("Test", textBlock.Text);
    }
}
```

## Test Categories

Use traits to categorize tests:

```csharp
[Trait("Category", "Unit")]
public class UnitTests { }

[Trait("Category", "Integration")]
public class IntegrationTests { }

[Trait("Category", "UI")]
public class UITests { }
```

## Running Tests

```bash
# Run all tests
dotnet test

# Run specific category
dotnet test --filter "Category=Unit"

# Run with coverage
dotnet test --collect:"XPlat Code Coverage"
```

## Best Practices

### Arrange-Act-Assert

```csharp
[Fact]
public void Test_Scenario_ExpectedBehavior()
{
    // Arrange
    var sut = new SystemUnderTest();
    
    // Act
    var result = sut.DoSomething();
    
    // Assert
    Assert.Equal(expected, result);
}
```

### Mock Dependencies

- Use Moq for mocking interfaces
- Don't mock what you don't own (wrap external dependencies)
- Verify important interactions

### Test Naming

Format: `MethodName_Scenario_ExpectedBehavior`

```csharp
public void LoadAsync_WhenPathIsNull_ThrowsArgumentNullException()
public void Items_AfterLoad_ContainsExpectedCount()
public void SaveCommand_WhenValid_CallsService()
```

## Checklist

- [ ] Unit tests for ViewModels
- [ ] Unit tests for Services
- [ ] Integration tests for P4 operations
- [ ] UI tests for critical views
- [ ] Tests follow Arrange-Act-Assert
- [ ] Dependencies are mocked
- [ ] Tests are categorized with traits
