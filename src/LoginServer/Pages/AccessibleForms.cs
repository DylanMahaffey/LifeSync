using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace LoginServer.Pages;

/// <summary>Tells screen readers which fields are required or wrong, and puts focus on the first wrong one.</summary>
[HtmlTargetElement("input", Attributes = "asp-for")]
public class AccessibleInputTagHelper : TagHelper
{
    [HtmlAttributeName("asp-for")]
    public ModelExpression For { get; set; } = null!;

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (output.Attributes["type"]?.Value is "hidden" or "checkbox")
        {
            return;
        }

        if (For.Metadata.IsRequired)
        {
            output.Attributes.SetAttribute("aria-required", "true");
        }

        if (ViewContext.ModelState.GetFieldValidationState(For.Name) == ModelValidationState.Invalid)
        {
            var hint = output.Attributes["aria-describedby"]?.Value;
            output.Attributes.SetAttribute("aria-describedby", $"{ErrorFocus.IdFor(For)} {hint}".TrimEnd());
            output.Attributes.SetAttribute("aria-invalid", "true");
            ErrorFocus.Claim(ViewContext, output);
        }
    }
}

/// <summary>Gives each field's error an ID, so the field can refer to it.</summary>
[HtmlTargetElement("span", Attributes = "asp-validation-for")]
public class AccessibleErrorTagHelper : TagHelper
{
    [HtmlAttributeName("asp-validation-for")]
    public ModelExpression For { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output) =>
        output.Attributes.SetAttribute("id", ErrorFocus.IdFor(For));
}

/// <summary>Announces errors about the whole form, and puts focus on them.</summary>
[HtmlTargetElement("div", Attributes = "asp-validation-summary")]
public class AccessibleSummaryTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (ViewContext.ModelState[""]?.Errors.Count > 0)
        {
            output.Attributes.SetAttribute("role", "alert");
            output.Attributes.SetAttribute("tabindex", "-1"); // Lets it take focus without adding a Tab stop.
            ErrorFocus.Claim(ViewContext, output);
        }
    }
}

internal static class ErrorFocus
{
    private static readonly object Claimed = new();

    public static string IdFor(ModelExpression field) => $"{field.Name}-error";

    /// <summary>Focuses this element when the page opens, unless an earlier error already has the focus.</summary>
    public static void Claim(ViewContext view, TagHelperOutput output)
    {
        if (view.HttpContext.Items.TryAdd(Claimed, true))
        {
            output.Attributes.SetAttribute(new TagHelperAttribute("autofocus"));
        }
    }
}
