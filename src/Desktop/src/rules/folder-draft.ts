import type { DefaultExceptionDto, DesktopFolderRuleDto } from "../../../../contracts/generated/ts/ipc.ts";
import type { ProfileDraftAccess } from "../profiles/profile-draft-access.ts";

/** null means the caller has no successful, authoritative ListDefaultExceptions response. */
export function systemRootFrom(defaults: readonly DefaultExceptionDto[] | null): string | undefined {
  const roots = defaults?.filter((item) => item.key === "system-drive-root");
  if (roots?.length !== 1) return undefined;
  const root = roots[0]!;
  return root.enabled === true && root.classification === "protectedSystemComponent"
    && root.package === undefined && root.fullPath !== undefined && /^[A-Za-z]:\\$/.test(root.fullPath)
    ? root.fullPath : undefined;
}

export type FolderRowKind = "ordinary" | "root" | "unresolved";

/** Never implement Win32 normalization here: ambiguous legacy spellings stay visible but read-only. */
export function folderRowKind(rule: Readonly<DesktopFolderRuleDto>, root: string | undefined): FolderRowKind {
  if (root === undefined) return "unresolved";
  const path = rule.folderPath;
  // Only legacy nonrecursive root entries mirror the fixed default. A stored
  // recursive root is an explicit user rule (FLD-004/N2), not that default.
  if (path.toUpperCase() === root.toUpperCase()) return rule.includeSubfolders ? "ordinary" : "root";
  // A conventional absolute drive path or plain UNC share is lexically distinct
  // from the protected drive root. Do not guess what device/relative paths,
  // dot segments or noncanonical separators mean on the user's actual host.
  const drive = /^[a-z]:\\/i.test(path);
  const unc = path.startsWith("\\\\");
  if (!drive && !unc) return "unresolved";
  if (drive && path.length === 3) return "ordinary"; // another absolute drive root
  const rest = path.slice(drive ? 3 : 2);
  const segments = rest.split("\\");
  if (unc && segments.length < 2) return "unresolved";
  const ordinary = segments.every((part) => part.length > 0
    && !/[ .]$/.test(part) && !/[<>:"/|?*\u0000-\u001f]/u.test(part));
  return ordinary ? "ordinary" : "unresolved";
}

type FolderDraftEdit = { kind: "remove" } | { kind: "subfolders"; include: boolean };
export type FolderDraftProposal = FolderDraftEdit & { index: number; expected: Readonly<DesktopFolderRuleDto> };

export function applyFolderDraftProposal(
  rules: readonly DesktopFolderRuleDto[], root: string | undefined, access: ProfileDraftAccess, proposal: FolderDraftProposal,
): DesktopFolderRuleDto[] | undefined {
  if (access !== "editable" || !Number.isInteger(proposal.index) || proposal.index < 0) return undefined;
  const selected = rules[proposal.index];
  if (!selected || folderRowKind(selected, root) !== "ordinary") return undefined;
  const expected = proposal.expected;
  if (selected.folderPath !== expected.folderPath || selected.displayName !== expected.displayName
      || selected.includeSubfolders !== expected.includeSubfolders) return undefined;
  if (proposal.kind === "remove") {
    return rules.filter((_, n) => n !== proposal.index).map((rule) => ({ ...rule }));
  }
  if (selected.includeSubfolders === proposal.include) return undefined;
  return rules.map((rule, n) => n === proposal.index ? { ...rule, includeSubfolders: proposal.include } : { ...rule });
}
