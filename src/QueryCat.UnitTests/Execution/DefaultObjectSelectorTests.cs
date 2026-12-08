using Xunit;
using QueryCat.Backend.Commands;
using QueryCat.Backend.Core.Execution;
using QueryCat.Backend.Execution;

namespace QueryCat.UnitTests.Execution;

/// <summary>
/// Tests for <see cref="DefaultObjectSelector" />.
/// </summary>
public class DefaultObjectSelectorTests
{
    private readonly DefaultObjectSelector _selector = new();

    private sealed class Settings : Dictionary<string, string>;

    [Fact]
    public async Task SelectByIndex_Array_ShouldReturnCorrectValueByIndex()
    {
        // Arrange.
        var target = new[] { 1, 2, 3 };
        var context = new ObjectSelectorContext(target);

        // Act.
        var token = (await _selector.SelectByIndexAsync(context, [1], TestContext.Current.CancellationToken))!.Value;

        // Assert.
        Assert.Equal(2, token.Value);
    }

    [Fact]
    public async Task SetValue_Array_SetCorrectly()
    {
        // Arrange.
        var target = new[] { 1, 2, 3 };
        var context = new ObjectSelectorContext(target);
        context.Push(new ObjectSelectorContext.Token(target, Indexes: [1]));

        // Act.
        await _selector.SetValueAsync(context, 5, TestContext.Current.CancellationToken);

        // Assert.
        Assert.Equal(5, target[1]);
    }

    [Fact]
    public async Task SelectByIndex_Dictionary_ShouldReturnCorrectValueByIndex()
    {
        // Arrange.
        var target = new Dictionary<string, int>
        {
            ["item1"] = 10,
            ["item2"] = 25,
        };
        var context = new ObjectSelectorContext(target);

        // Act.
        var token = (await _selector.SelectByIndexAsync(context, ["item2"], TestContext.Current.CancellationToken))!.Value;

        // Assert.
        Assert.Equal(25, token.Value);
    }

    [Fact]
    public async Task SelectByIndex_DictionaryBaseClass_ShouldReturnCorrectValueByIndex()
    {
        // Arrange.
        var target = new Settings
        {
            ["token"] = "0x1",
            ["refresh"] = "2026-11-09",
        };
        var context = new ObjectSelectorContext(target);

        // Act.
        var token = (await _selector.SelectByIndexAsync(context, ["token"], TestContext.Current.CancellationToken))!.Value;

        // Assert.
        Assert.Equal("0x1", token.Value);
    }

    [Fact]
    public async Task SetValue_DictionaryBaseClass_ShouldSetCorrectValueByIndex()
    {
        // Arrange.
        var target = new Settings
        {
            ["token"] = "0x1",
            ["refresh"] = "2026-11-09",
        };
        var context = new ObjectSelectorContext(target);
        context.Push(new ObjectSelectorContext.Token(target, Indexes: ["token"]));

        // Act.
        await _selector.SetValueAsync(context, "0x2", TestContext.Current.CancellationToken);

        // Assert.
        Assert.Equal("0x2", target["token"]);
    }

    [Fact]
    public async Task SetValue_Dictionary_SetCorrectly()
    {
        // Arrange.
        var target = new Dictionary<string, int>
        {
            ["item1"] = 10,
            ["item2"] = 25,
        };
        var context = new ObjectSelectorContext(target);
        context.Push(new ObjectSelectorContext.Token(target, Indexes: ["item2"]));

        // Act.
        await _selector.SetValueAsync(context, 13, TestContext.Current.CancellationToken);

        // Assert.
        Assert.Equal(13, target["item2"]);
    }

    [Fact]
    public async Task SelectByProperty_UnknownProperty_ShouldReturnNull()
    {
        // Arrange.
        var context = new ObjectSelectorContext("test");

        // Act.
        var token = await _selector.SelectByPropertyAsync(context, "Unknown", TestContext.Current.CancellationToken);

        // Assert.
        Assert.Null(token);
    }

    [Fact]
    public async Task SelectByProperty_UnknownPropertyWithThrowIfPropertyNotFound_ShouldThrow()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfPropertyNotFound = true };
        var context = new ObjectSelectorContext("test");

        // Act & Assert.
        await Assert.ThrowsAsync<CannotFindIdentifierException>(async () =>
            await selector.SelectByPropertyAsync(context, "Unknown", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SelectByProperty_ExistingPropertyWithThrowIfPropertyNotFound_ShouldReturnValue()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfPropertyNotFound = true };
        var context = new ObjectSelectorContext("test");

        // Act.
        var token = (await selector.SelectByPropertyAsync(context, "Length", TestContext.Current.CancellationToken))!.Value;

        // Assert.
        Assert.Equal(4, token.Value);
    }

    [Fact]
    public async Task SelectByIndex_OutOfRange_ShouldReturnNull()
    {
        // Arrange.
        var context = new ObjectSelectorContext(new[] { 1, 2, 3 });

        // Act.
        var token = await _selector.SelectByIndexAsync(context, [5], TestContext.Current.CancellationToken);

        // Assert.
        Assert.Null(token);
    }

    [Fact]
    public async Task SelectByIndex_OutOfRangeWithThrowIfIndexNotFound_ShouldThrow()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfIndexNotFound = true };
        var context = new ObjectSelectorContext(new[] { 1, 2, 3 });

        // Act & Assert.
        await Assert.ThrowsAsync<CannotFindIndexException>(async () =>
            await selector.SelectByIndexAsync(context, [5], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SelectByIndex_MissingDictionaryKeyWithThrowIfIndexNotFound_ShouldThrow()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfIndexNotFound = true };
        var context = new ObjectSelectorContext(new Dictionary<string, int> { ["item1"] = 10 });

        // Act & Assert.
        await Assert.ThrowsAsync<CannotFindIndexException>(async () =>
            await selector.SelectByIndexAsync(context, ["item2"], TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SelectByIndex_MissingDictionaryKeyWithThrowIfIndexNotFound_ShouldExposeIndexes()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfIndexNotFound = true };
        var context = new ObjectSelectorContext(new Dictionary<string, int> { ["item1"] = 10 });
        object?[] indexes = ["item2"];

        // Act.
        var exception = await Assert.ThrowsAnyAsync<CannotFindIdentifierException>(async () =>
            await selector.SelectByIndexAsync(context, indexes, TestContext.Current.CancellationToken));
        indexes[0] = "changed";

        // Assert.
        var indexException = Assert.IsType<CannotFindIndexException>(exception);
        Assert.Equal(["item2"], indexException.Indexes);
        Assert.Equal("[item2]", indexException.Name);
    }

    [Fact]
    public async Task SelectByProperty_NullObjectInPath_ShouldReturnNull()
    {
        // Arrange.
        var context = CreateContextWithNullLastValue();

        // Act.
        var token = await _selector.SelectByPropertyAsync(context, "Length", TestContext.Current.CancellationToken);

        // Assert.
        Assert.Null(token);
    }

    [Fact]
    public async Task SelectByProperty_NullObjectInPathWithThrowIfNullInPath_ShouldThrow()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfNullInPath = true };
        var context = CreateContextWithNullLastValue();

        // Act.
        var exception = await Assert.ThrowsAsync<CannotResolveNullObjectException>(async () =>
            await selector.SelectByPropertyAsync(context, "Length", TestContext.Current.CancellationToken));

        // Assert.
        Assert.Equal("Length", exception.Name);
    }

    [Fact]
    public async Task SelectByIndex_NullObjectInPath_ShouldReturnNull()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfIndexNotFound = true };
        var context = CreateContextWithNullLastValue();

        // Act.
        var token = await selector.SelectByIndexAsync(context, [0], TestContext.Current.CancellationToken);

        // Assert.
        Assert.Null(token);
    }

    [Fact]
    public async Task SelectByIndex_NullObjectInPathWithThrowIfNullInPath_ShouldThrow()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfNullInPath = true };
        var context = CreateContextWithNullLastValue();

        // Act.
        var exception = await Assert.ThrowsAsync<CannotResolveNullObjectException>(async () =>
            await selector.SelectByIndexAsync(context, [0, "key"], TestContext.Current.CancellationToken));

        // Assert.
        Assert.Equal("[0, key]", exception.Name);
    }

    [Fact]
    public async Task SelectByProperty_EmptyContext_ShouldThrowInvalidOperation()
    {
        // Arrange.
        var selector = new DefaultObjectSelector { ThrowIfNullInPath = true };
        var context = new ObjectSelectorContext();

        // Act & Assert.
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await selector.SelectByPropertyAsync(context, "Length", TestContext.Current.CancellationToken));
    }

    private static ObjectSelectorContext CreateContextWithNullLastValue()
    {
        var context = new ObjectSelectorContext(new object());
        context.Push(new ObjectSelectorContext.Token(null));
        return context;
    }
}
