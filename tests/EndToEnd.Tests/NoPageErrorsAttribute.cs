using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.Playwright;
using Xunit.v3;

namespace EndToEnd.Tests;

/// <summary>Fails each test whose pages had a failed script or wrote an error to the browser console.</summary>
[AttributeUsage(AttributeTargets.Assembly)]
public sealed class NoPageErrorsAttribute : BeforeAfterTestAttribute
{
    /// <summary>The errors of each running test, by its ID.</summary>
    private static readonly ConcurrentDictionary<string, ConcurrentQueue<string>> Errors = new();

    /// <summary>Collects the errors of every tab in this browser profile, for the test that is running now.</summary>
    public static void Watch(IBrowserContext context)
    {
        var errors = Errors.GetOrAdd(TestContext.Current.Test!.UniqueID, _ => new());
        context.WebError += (_, failure) => errors.Enqueue(failure.Error);
        context.Console += (_, message) =>
        {
            // The browser reports every answer that isn't a success. Tests cause those on purpose, and check what the page says.
            if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource", StringComparison.Ordinal))
            {
                errors.Enqueue(message.Text);
            }
        };
    }

    public override void After(MethodInfo methodUnderTest, IXunitTest test)
    {
        if (Errors.TryRemove(test.UniqueID, out var errors))
        {
            Assert.True(errors.IsEmpty, $"Pages wrote errors to the browser console:\n{string.Join('\n', errors.Distinct())}");
        }
    }
}
