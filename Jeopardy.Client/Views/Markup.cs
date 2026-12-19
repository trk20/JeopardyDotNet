using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetWasm.UI;
using NetWasm.UI.Dom;
using NetWasm.UI.Reactive;
using static NetWasm.UI.Html;

namespace Jeopardy.Client.Views;

public static class Markup
{
    /// <summary>
    /// Keyed list whose rows stay built while their key stays in the list. 
    /// Rows read their current item through the accessor, 
    /// so changed items update the row's text and attributes instead of rebuilding it like <c>Each</c>.
    /// </summary>
    public static For<TKey, TKey> EachInPlace<T, TKey>(Func<IReadOnlyList<T>> items, Func<T, TKey> key, Func<Func<T>, Node> render)
        where TKey : notnull
    {
        var current = new Computed<IReadOnlyList<T>>(items);
        return Each(() => current.Value.Select(key).ToList(), k => k, k =>
        {
            var comparer = EqualityComparer<TKey>.Default;
            var last = current.Peek().First(i => comparer.Equals(key(i), k));
            // The item is recomputed when the list changes, which can come before the row of a removed key is
            // disposed, so that row keeps its last item.
            var item = new Computed<T>(() => last = current.Value.FirstOrDefault(i => comparer.Equals(key(i), k), last));
            return render(() => item.Value);
        });
    }

    /// <summary>Shows the view for the selected value, and builds it again only when the value changes.</summary>
    public static For<T, T> Switch<T>(Func<T> selected, Func<T, Node> render) where T : notnull
    {
        var value = new Computed<T>(selected);
        return Each(() => [value.Value], v => v, render);
    }

    /// <summary>Returns a class attribute with every name that isn't null or empty.</summary>
    public static Attr Classes(params Func<string?>[] names) =>
        Class(() => string.Join(' ', names.Select(n => n()).Where(n => !string.IsNullOrEmpty(n))));

    public static Listener Submit(Action handler) => On("submit", handler, ListenerFlags.PreventDefault);

    public static Element TextField(Signal<string> text, string placeholder, int maxLength, string extraClass = "") =>
        Input(Classes(() => "field", () => extraClass), Placeholder(placeholder),
            Attr("maxlength", maxLength.ToString(CultureInfo.InvariantCulture)), Attr("autocomplete", "off"), Spread(Bind(text)));

    public static Element NumberField(Signal<string> text, params Content[] attributes) =>
        Input([Type("number"), Attr("inputmode", "numeric"), Attr("step", "1"), .. attributes, Spread(Bind(text))]);
}
