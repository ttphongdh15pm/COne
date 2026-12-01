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

        foreach (var control in elements.Where(IsNamedControl).Where(e => string.IsNullOrWhiteSpace(AccessibleName(e, roots)) && !HasLabel(e, roots)))
        {
            problems.Add($"{control.LocalName} without a name a screen reader can say: {Describe(control)}");
        }

        foreach (var field in elements.Where(IsField).Where(f => !HasLabel(f, roots)))
        {
            problems.Add($"form field without a label: {Describe(field)}");
        }

        // Hidden from screen readers but still reachable with Tab: a stop that says nothing (WCAG 4.1.2).
        foreach (var silent in roots.SelectMany(e => e.DescendantsAndSelf<IElement>()).Where(e => IsAriaHiddenButShown(e) && IsFocusable(e)))
        {
            problems.Add($"focusable element hidden from screen readers: {Describe(silent)}");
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

    // aria-hidden, but not removed from the page: such an element can still take keyboard focus. Closed popups (display:none,
    // hidden) cannot.
    private static bool IsAriaHiddenButShown(IElement element)
    {
        var ariaHidden = false;
        for (var current = element; current is not null; current = current.ParentElement)
        {
            if (current.HasAttribute("hidden")
                || (current.GetAttribute("style") ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Contains("display:none", StringComparison.Ordinal))
            {
                return false;
            }

            ariaHidden |= current.GetAttribute("aria-hidden") == "true";
        }

        return ariaHidden;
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

    // Native fields, and the ARIA widgets components draw instead (Radzen's dropdown is a div role="combobox", the editor a
    // contenteditable div).
    private static bool IsField(IElement element) => element.LocalName switch
    {
        "input" => !FieldTypesWithoutLabel.Contains(element.GetAttribute("type") ?? "text", StringComparer.OrdinalIgnoreCase),
        "select" or "textarea" => true,
        _ => element.GetAttribute("contenteditable") is "" or "true"
             || element.GetAttribute("role") is "combobox" or "listbox" or "textbox" or "searchbox" or "spinbutton" or "slider" or "radiogroup",
    };

    private static bool IsFocusable(IElement element)
    {
        if (element.HasAttribute("inert") || element.HasAttribute("disabled") || element.GetAttribute("tabindex") == "-1")
        {
            return false;
        }

        return element.LocalName is "button" or "select" or "textarea"
               || (element.LocalName == "a" && element.HasAttribute("href"))
               || (element.LocalName == "input" && element.GetAttribute("type") != "hidden")
               || (int.TryParse(element.GetAttribute("tabindex"), out var index) && index >= 0);
    }

    private static bool HasLabel(IElement field, IElement[] roots)
    {
        // The rich text editor's editable area is named by cone-editor.js from data-editor-label when the browser runs it.
        if (field.GetAttribute("contenteditable") is not null && !string.IsNullOrWhiteSpace(field.Closest("[data-editor-label]")?.GetAttribute("data-editor-label")))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(field.GetAttribute("aria-label")) || !string.IsNullOrWhiteSpace(field.GetAttribute("title"))
            || !string.IsNullOrWhiteSpace(LabelledBy(field, roots)) || (IsField(field) && field.Closest("label") is not null))
        {
            return true;
        }

        return !string.IsNullOrEmpty(field.Id)
            && roots.Any(r => r.DescendantsAndSelf<IElement>().Any(e => e.LocalName == "label" && e.GetAttribute("for") == field.Id));
    }

    /// <summary>
    /// What a screen reader would say for a control, roughly, in the order of the accessible name rules: aria-labelledby, then
    /// aria-label, then its text without icons, then an image's alt, then title.
    /// </summary>
    public static string AccessibleName(IElement element, IElement[] roots)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (LabelledBy(element, roots) is { Length: > 0 } labelledBy)
        {
            return labelledBy;
        }

        if (element.GetAttribute("aria-label") is { Length: > 0 } label && !string.IsNullOrWhiteSpace(label))
        {
            return label;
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

    // The text of the elements aria-labelledby points at; empty when they do not exist.
    private static string LabelledBy(IElement element, IElement[] roots)
    {
        var ids = (element.GetAttribute("aria-labelledby") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var all = roots.SelectMany(r => r.DescendantsAndSelf<IElement>()).ToList();
        return string.Join(' ', ids.Select(id => all.FirstOrDefault(e => e.Id == id)?.TextContent.Trim()).Where(t => !string.IsNullOrEmpty(t)));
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
