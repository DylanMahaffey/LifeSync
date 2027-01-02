using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using Microsoft.Playwright;

namespace EndToEnd.Tests;

/// <summary>Checks one page, as it is now, against rule 14 in AGENTS.md.</summary>
public static class Accessibility
{
    private const int NarrowWidth = 320;

    private static readonly AxeRunOptions Rules = new()
    {
        RunOnly = RunOnlyOptions.Tags("wcag2a", "wcag2aa", "wcag21a", "wcag21aa", "wcag22aa", "best-practice"),
    };

    // Every problem with how errors and hints are tied to their fields. axe doesn't look for these.
    private const string FormProblems = """
        () => {
            const problems = [];
            const describes = (field, element) =>
                element.id !== "" && (field.getAttribute("aria-describedby") ?? "").split(" ").includes(element.id);
            const fields = [...document.querySelectorAll("input:not([type=hidden]), select, textarea")];
            for (const field of fields.filter(field => field.hasAttribute("data-val-required") && field.type !== "checkbox")) {
                if (field.getAttribute("aria-required") !== "true") problems.push(`${field.name} isn't announced as required`);
            }
            for (const hint of document.querySelectorAll(".hint")) {
                if (!fields.some(field => describes(field, hint))) problems.push("A hint isn't tied to a field");
            }

            const errors = [...document.querySelectorAll(".field-validation-error")];
            for (const error of errors) {
                const field = fields.find(field => field.name === error.dataset.valmsgFor);
                if (!describes(field, error)) problems.push(`The error for ${field.name} isn't tied to it`);
                if (field.getAttribute("aria-invalid") !== "true") problems.push(`${field.name} isn't announced as invalid`);
            }

            const summary = document.querySelector(".validation-summary-errors");
            const first = summary ?? fields.find(field => field.name === errors[0]?.dataset.valmsgFor);
            if (first && document.activeElement !== first) problems.push("Focus isn't on the first error");
            if (first && !document.title.startsWith("Error: ")) problems.push("The title doesn't mention the error");
            return problems;
        }
        """;

    // Behind an open popup and in an inert part of the page, nothing can be reached. That is how it should be.
    private const string Controls = """
        [...(document.querySelector("dialog:modal") ?? document).querySelectorAll("a[href], button, input:not([type=hidden]), select, textarea, [tabindex='0']")]
            .filter(control => control.checkVisibility() && !control.closest("[inert]"))
        """;

    // How often Tab is pressed to pass every control. A date takes 4 times: month, day, year and calendar. So
    // does a time: hour, minute, AM or PM, and clock.
    private const string CountStops = $"""
        () => {Controls}.reduce((stops, control) => stops + (["date", "time"].includes(control.type) ? 4 : 1), 0)
        """;

    private const string CountControls = $$"""
        () => {
            document.activeElement.blur();
            window.reached = new Set();
            return {{Controls}}.length;
        }
        """;

    // Notes the focused control, and returns what is wrong with its outline. The contrast must be at least 3 to 1.
    private const string CheckFocus = """
        () => {
            const control = document.activeElement;
            if (control === document.body) return null;
            window.reached.add(control);

            const channels = color => color.match(/[\d.]+/g).map(Number);
            const luminance = color => {
                const [r, g, b] = channels(color).map(c => c / 255).map(c => c <= .04045 ? c / 12.92 : ((c + .055) / 1.055) ** 2.4);
                return .2126 * r + .7152 * g + .0722 * b;
            };
            let behind = control.parentElement;
            while (behind && channels(getComputedStyle(behind).backgroundColor)[3] === 0) behind = behind.parentElement;
            const background = luminance(behind ? getComputedStyle(behind).backgroundColor : "rgb(255, 255, 255)");
            const { outlineStyle, outlineWidth, outlineColor } = getComputedStyle(control);
            const outline = luminance(outlineColor);
            const contrast = (Math.max(outline, background) + .05) / (Math.min(outline, background) + .05);
            return outlineStyle === "none" || outlineWidth === "0px" || contrast < 3
                ? `${control.outerHTML} has a faint focus outline: ${outlineWidth}, contrast ${contrast.toFixed(2)}`
                : null;
        }
        """;

    public static async Task IsAccessibleAsync(this IPage page)
    {
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var problems = new List<string>(await page.EvaluateAsync<string[]>(FormProblems));

        var axe = await page.RunAxe(Rules);
        problems.AddRange(axe.Violations.Select(violation => $"{violation.Help}: {violation.Nodes[0].Html}"));

        var headings = await page.Locator("h1").CountAsync();
        if (headings != 1)
        {
            problems.Add($"There are {headings} main headings");
        }

        await CheckKeyboardAsync(page, problems);

        var size = page.ViewportSize!;
        await page.SetViewportSizeAsync(NarrowWidth, size.Height);
        var width = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        if (width > NarrowWidth)
        {
            problems.Add($"It's {width} pixels wide on a {NarrowWidth} pixel screen");
        }

        await page.SetViewportSizeAsync(size.Width, size.Height);
        Assert.True(problems.Count == 0, $"{page.Url}\n{string.Join('\n', problems.Distinct())}");
    }

    private static async Task CheckKeyboardAsync(IPage page, List<string> problems)
    {
        var controls = await page.EvaluateAsync<int>(CountControls);
        var stops = await page.EvaluateAsync<int>(CountStops);
        for (var press = 0; press < stops + 2; press++) // Two more, because focus can start or pause outside the page.
        {
            await page.Keyboard.PressAsync("Tab");
            if (await page.EvaluateAsync<string?>(CheckFocus) is { } problem)
            {
                problems.Add(problem);
            }
        }

        var reached = await page.EvaluateAsync<int>("window.reached.size");
        if (reached < controls)
        {
            problems.Add($"The keyboard reaches {reached} of {controls} controls");
        }
    }
}
