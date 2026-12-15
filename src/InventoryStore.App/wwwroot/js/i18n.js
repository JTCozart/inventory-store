/**
 * Translations for scripts. Load it before every other script, after /i18n/<code>.js.
 *
 *   t('Save')   t('Moved to {0}', name)   tn(count, '{0} item', '{0} items')
 *
 * The English text is the key, see Texts.cs. Pass whole literal sentences, never joined parts.
 * Values are inserted as they are: escape them when the result goes into innerHTML.
 */
window.t = function (text) {
    var values = arguments;
    var translated = (window.I18N && window.I18N[text]) || text;
    if (values.length === 1) return translated;
    return translated.replace(/\{(\d+)\}/g, function (whole, i) {
        var value = values[+i + 1];
        return value === undefined ? whole : value;
    });
};

window.tn = function (count, one, many) {
    var values = Array.prototype.slice.call(arguments, 3);
    return window.t.apply(null, [Number(count) === 1 ? one : many, count].concat(values));
};

// For Intl and toLocale…(): the browser's own variant (en-GB, de-AT) where it fits the chosen language.
window.APP_LOCALE = (function () {
    var lang = document.documentElement.lang || 'en';
    return (navigator.languages || []).find(function (l) { return l.split('-')[0] === lang; }) || lang;
}());
