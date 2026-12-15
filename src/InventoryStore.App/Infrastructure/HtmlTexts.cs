using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using static InventoryStore.Application.Localization.Texts;

namespace InventoryStore.App.Infrastructure;

public static class HtmlTexts
{
    /// <summary>T for sentences with markup in them. The values are HTML-encoded, the sentence is not.</summary>
    public static IHtmlContent THtml(string html, params object?[] values) =>
        new HtmlString(T(html, values.Select(v => v is IHtmlContent ? v : (object)HtmlEncoder.Default.Encode($"{v}")).ToArray()));
}
