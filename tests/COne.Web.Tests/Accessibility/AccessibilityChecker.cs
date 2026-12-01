using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace COne.Web.Tests.Accessibility;

/// <summary>
/// CT-109 (NFR-08, WCAG 2.1 AA): the checks that can be read from rendered markup. It cannot judge everything a screen
/// reader user meets (order, wording, live behaviour); those are checked by hand.
/// </summary>
public static class AccessibilityChecker
{
    private static readonly string[] FieldTypesWithoutLabel = ["hidden", "submit", "button", "reset", "image"];

    public static IReadOnlyList<string> Check<TComponent>(IRenderedComponent<TComponent> rendered, bool wholePage = false)
        where TComponent : IComponent
    {
        ArgumentNullException.ThrowIfNull(rendered);
        var problems = new List<string>();
        var roots = rendered.Nodes.OfType<IElement>().ToArray();
        var elements = roots.SelectMany(e => e.DescendantsAndSelf<IElement>()).Where(e => !IsHidden(e)).ToList();

        foreach (var image in elements.Where(e => e.LocalName == "img" && !e.HasAttribute("alt")))
        {
            problems.Add($"img without alt: {Describe(image)}");
        }

        foreach (var control in elements.Where(IsNamedControl).Where(e => string.IsNullOrWhiteSpace(AccessibleName(e)) && !HasLabel(e, roots)))
        {
            problems.Add($"{control.LocalName} without a name a screen reader can say: {Describe(control)}");
        }

        foreach (var field in elements.Where(IsField).Where(f => !HasLabel(f, roots)))
        {
            problems.Add($"form field without a label: {Describe(field)}");
        }

        foreach (var focusable in elements.Where(e => int.TryParse(e.GetAttribute("tabindex"), out var index) && index > 0))
        {
            problems.Add($"tabindex above 0 changes the keyboard order: {Describe(focusable)}");
        }

        foreach (var id in elements.Select(e => e.Id).Where(id => !string.IsNullOrEmpty(id)).GroupBy(id => id).Where(g => g.Count() > 1))
        {
            problems.Add($"duplicate id \"{id.Key}\"");
        }

        if (wholePage)
        {
            var headings = elements.Count(e => e.LocalName == "h1");
            if (headings != 1)
            {
                problems.Add($"a page needs exactly one h1, found {headings}");
            }
        }

        return problems;
    }

    public static void ShouldBeAccessible<TComponent>(this IRenderedComponent<TComponent> rendered, bool wholePage = false)
        where TComponent : IComponent
    {
        var problems = Check(rendered, wholePage);
        problems.ShouldBeEmpty(string.Join(Environment.NewLine, problems));
    }

    // Hidden from everyone (and so from screen readers) or only from screen readers.
    private static bool IsHidden(IElement element)
    {
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (current.GetAttribute("aria-hidden") == "true" || current.HasAttribute("hidden")
                || (current.GetAttribute("style") ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNamedControl(IElement element) =>
        element.LocalName == "button"
        || (element.LocalName == "a" && element.HasAttribute("href"))
        || element.GetAttribute("role") is "button" or "link" or "menuitem" or "tab" or "switch" or "checkbox" or "radio";

    private static bool IsField(IElement element) => element.LocalName switch
    {
        "input" => !FieldTypesWithoutLabel.Contains(element.GetAttribute("type") ?? "text", StringComparer.OrdinalIgnoreCase),
        "select" or "textarea" => true,
        _ => false,
    };

    private static bool HasLabel(IElement field, IElement[] roots)
    {
        if (!string.IsNullOrWhiteSpace(field.GetAttribute("aria-label")) || !string.IsNullOrWhiteSpace(field.GetAttribute("title"))
            || field.HasAttribute("aria-labelledby") || field.Closest("label") is not null)
        {
            return true;
        }

        return !string.IsNullOrEmpty(field.Id)
            && roots.Any(r => r.DescendantsAndSelf<IElement>().Any(e => e.LocalName == "label" && e.GetAttribute("for") == field.Id));
    }

    /// <summary>What a screen reader would say for a control, roughly: its label attributes, else its text without icons.</summary>
    public static string AccessibleName(IElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (element.GetAttribute("aria-label") is { Length: > 0 } label && !string.IsNullOrWhiteSpace(label))
        {
            return label;
        }

        if (element.HasAttribute("aria-labelledby"))
        {
            return element.GetAttribute("aria-labelledby") ?? string.Empty;
        }

        var text = string.Concat(element.ChildNodes.Select(SpokenText)).Trim();
        if (text.Length > 0)
        {
            return text;
        }

        // An image inside a link or button names it through its alt text.
        var alt = element.QuerySelectorAll("img").Select(i => i.GetAttribute("alt")).FirstOrDefault(a => !string.IsNullOrWhiteSpace(a));
        return alt ?? element.GetAttribute("title") ?? string.Empty;
    }

    // Icon ligatures (<i class="rzi">add</i>) are drawn as pictures; a screen reader would read the word, which is no name.
    private static string SpokenText(INode node) => node switch
    {
        IElement element when element.GetAttribute("aria-hidden") == "true" || element.ClassList.Contains("rzi")
                              || element.ClassList.Contains("notranslate") => string.Empty,
        IElement element => element.GetAttribute("aria-label") ?? string.Concat(element.ChildNodes.Select(SpokenText)),
        _ => node.TextContent,
    };

    private static string Describe(IElement element)
    {
        var html = element.OuterHtml;
        return html.Length > 200 ? html[..200] + "…" : html;
    }
}
