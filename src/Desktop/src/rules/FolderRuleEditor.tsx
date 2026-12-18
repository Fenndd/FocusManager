import type { DefaultExceptionDto, DesktopFolderRuleDto } from "../../../../contracts/generated/ts/ipc.ts";
import type { Language } from "../i18n.ts";
import type { ProfileDraftAccess } from "../profiles/profile-draft-access.ts";
import en from "../locales/folder-editor/en.json" with { type: "json" };
import ru from "../locales/folder-editor/ru.json" with { type: "json" };
import { applyFolderDraftProposal, folderRowKind, systemRootFrom } from "./folder-draft.ts";
import type { FolderDraftProposal } from "./folder-draft.ts";

const labels = { en, ru } satisfies Record<Language, Record<keyof typeof en, string>>;

type Props = {
  language: Language;
  rules: readonly DesktopFolderRuleDto[];
  defaults: readonly DefaultExceptionDto[] | null;
  access: ProfileDraftAccess;
  onDraftChange: (rules: readonly DesktopFolderRuleDto[]) => void;
};

/** Controlled presentation of existing rows; no picker, host path lookup or persistence. */
export function FolderRuleEditor({ language, rules, defaults, access, onDraftChange }: Props) {
  const t = labels[language];
  const root = systemRootFrom(defaults);
  function propose(proposal: FolderDraftProposal) {
    const next = applyFolderDraftProposal(rules, root, access, proposal);
    if (next !== undefined) onDraftChange(next);
  }
  return <section aria-label={t.folders}>
    <h3>{t.folders}</h3>
    {root === undefined ? <p role="status">{t.unknownRoot}</p>
      : <p>{t.fixedRoot}: <code>{root}</code>. {t.rootOnly}</p>}
    {access !== "editable" && <p>{t[access]}</p>}
    {rules.every((row) => folderRowKind(row, root) === "root") && <p role="status">{t.empty}</p>}
    <ul>{rules.map((row, index) => {
      const rowKind = folderRowKind(row, root);
      const editable = access === "editable" && rowKind === "ordinary";
      const caption = row.displayName ? row.displayName + " (" + row.folderPath + ")" : row.folderPath;
      const expected = { ...row };
      return <li key={JSON.stringify([index, row.folderPath, row.displayName])}>
        <span>{caption}</span>{" "}
        {editable ? <>
          <label><input type="checkbox" checked={row.includeSubfolders}
            aria-label={t.include + ": " + caption}
            onChange={(event) => propose({ kind: "subfolders", include: event.currentTarget.checked, index, expected })}/>
            {t.include}</label>{" "}
          <button type="button" aria-label={t.remove + ": " + caption}
            onClick={() => propose({ kind: "remove", index, expected })}>{t.remove}</button>
        </> : <>
          <span>{row.includeSubfolders ? t.includes : t.folderOnly}</span>
          {rowKind !== "ordinary" && <span>{" "}{t[rowKind]}</span>}
        </>}
      </li>;
    })}</ul>
  </section>;
}
