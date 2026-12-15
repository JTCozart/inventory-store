using InventoryStore.Application.Localization;
using Microsoft.Extensions.Localization;

namespace InventoryStore.App.Infrastructure;

/// <summary>Lets validation attributes translate their ErrorMessage with <see cref="Texts"/>.</summary>
public sealed class TextsLocalizer : IStringLocalizer
{
    public LocalizedString this[string name] => new(name, Texts.T(name));

    public LocalizedString this[string name, params object[] arguments] => new(name, Texts.T(name, arguments));

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
        Texts.Catalog(Texts.Current.Code).Select(entry => new LocalizedString(entry.Key, entry.Value));
}
