import { IntlMessageFormat } from "../lib/intl-messageformat/intl-messageformat.iife.js";
let data = { lang: "fr", messages: {} };
const formatters = new Map();
export function initI18n(newData) {
    data = {
        lang: newData?.lang || "fr",
        messages: newData?.messages ?? {}
    };
    formatters.clear();
}
export function loadI18nFromDocument(elementId = "i18n-data") {
    const element = document.getElementById(elementId);
    if (!element?.textContent) {
        return;
    }
    try {
        initI18n(JSON.parse(element.textContent));
    }
    catch (ex) {
        console.error("Traductions illisibles.", ex);
    }
}
/**
 * Message traduit : t("viewer.connect") ou t("viewer.devices", { count: 2 }).
 * Renvoie la clé si elle est absente, le message brut s'il ne peut pas être mis en forme.
 */
export function t(key, values) {
    const pattern = data.messages[key];
    if (pattern === undefined) {
        return key;
    }
    try {
        let formatter = formatters.get(key);
        if (!formatter) {
            formatter = new IntlMessageFormat(pattern, data.lang);
            formatters.set(key, formatter);
        }
        return String(formatter.format(values));
    }
    catch (ex) {
        console.error(`Message « ${key} » impossible à mettre en forme.`, ex);
        return pattern;
    }
}
if (typeof document !== "undefined") {
    loadI18nFromDocument();
}
//# sourceMappingURL=I18n.js.map