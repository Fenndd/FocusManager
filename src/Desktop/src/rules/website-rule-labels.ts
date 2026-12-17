import type { Language } from "../i18n.ts";
import en from "./i18n/en.json" with { type: "json" };
import ru from "./i18n/ru.json" with { type: "json" };

export const websiteRuleLabels = { en, ru } satisfies Record<Language, Record<keyof typeof en, string>>;
