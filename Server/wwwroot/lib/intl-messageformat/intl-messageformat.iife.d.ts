// Déclarations minimales pour intl-messageformat.iife.js (module ESM autonome de FormatJS, restauré par libman).
// Seule la partie utilisée par src/I18n.ts est décrite.
export type MessageValue = string | number | boolean | Date | null | undefined;

export declare class IntlMessageFormat {
    constructor(message: string, locales?: string | string[]);
    format(values?: Record<string, MessageValue>): string;
}

export default IntlMessageFormat;
