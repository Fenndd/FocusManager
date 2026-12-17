import en from "./i18n/en.json" with { type: "json" };
import ru from "./i18n/ru.json" with { type: "json" };

export type Language = "en" | "ru";
export const translations = { en, ru } satisfies Record<Language, Record<keyof typeof en, string>>;
