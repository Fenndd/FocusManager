/** SITE-002 and SITE-003 draft validation. The agent remains authoritative on save. */
const whitespace = /\p{White_Space}/u;
const controlOrBackslash = /[\u0000-\u001f\u007f\\]/u;
const absolutePrefix = /^[a-z][a-z\d+.-]*:\/\//i;
const ipv4Candidate = /^(?:0x[\da-f]+|\d+)(?:\.(?:0x[\da-f]+|\d+)){0,3}$/i;

function trimWhitespace(input: string): string {
  let start = 0;
  let end = input.length;
  while (start < end && whitespace.test(input.charAt(start))) start++;
  while (end > start && whitespace.test(input.charAt(end - 1))) end--;
  return input.slice(start, end);
}

// Match the canonical ProfileDocument hostPattern limit, including any wildcard or root dot.
const maxPatternLength = 255;
const maxDnsLabelLength = 63;

function hasValidDnsLabelLength(label: string): boolean {
  if (label.length > maxDnsLabelLength) return false;
  if (/^[\x00-\x7f]+$/.test(label)) return true;

  // Validate the wire label length for IDNs without replacing the stored spelling.
  // This parses a placeholder name locally; it performs no lookup or network access.
  const suffix = ".invalid";
  try {
    const ascii = new URL(`https://${label}${suffix}`).hostname;
    return ascii.endsWith(suffix) && ascii.length - suffix.length <= maxDnsLabelLength;
  } catch {
    return false;
  }
}

function isDnsSpelling(input: string, fromUri: boolean): boolean {
  const name = input.endsWith(".") ? input.slice(0, -1) : input;
  // Uri.CheckHostName is stricter for a bare pattern than Uri.TryCreate for a URL.
  const label = fromUri ? /^[\p{L}\p{M}\p{N}_-]+$/u : /^[\p{L}\p{N}][\p{L}\p{M}\p{N}_-]*$/u;
  return name.split(".").every((part) => label.test(part) && hasValidDnsLabelLength(part));
}

function parseUriHost(input: string): string | null {
  const prefix = absolutePrefix.exec(input)?.[0];
  if (!prefix) return null;
  const authority = input.slice(prefix.length).split(/[/?#]/, 1)[0];
  if (!authority || authority.indexOf("@") !== authority.lastIndexOf("@")) return null;

  const hostAndPort = authority.slice(authority.lastIndexOf("@") + 1);
  const match = /^(\[[^\]]+\]|[^\[\]:]+)(?::([0-9]*))?$/u.exec(hostAndPort);
  const host = match?.[1];
  if (!host || (match?.[2] && Number(match[2]) > 65_535)) return null;

  if (host.startsWith("[")) {
    // System.Uri.Host removes an IPv6 scope ID before returning the host.
    const literal = host.slice(1, -1).split("%", 1)[0];
    try {
      return new URL(`https://[${literal}]`).hostname;
    } catch {
      return null;
    }
  }

  if (!isDnsSpelling(host, true)) return null;
  if (ipv4Candidate.test(host)) {
    try {
      return new URL(`https://${host}`).hostname;
    } catch {
      // Numeric-looking DNS names (e.g. 999.0.0.1) are valid to System.Uri.
    }
  }
  return host.toLowerCase();
}

function normalizeHost(input: string): string | null {
  if (!input || input.includes("*")) return null;
  if (input.includes("://")) return parseUriHost(input);

  const first = input.split("/", 1)[0];
  if (!first) return null;
  if (first.includes(":")) {
    const host = parseUriHost(`https://${first}`);
    return host !== null && (host.startsWith("[") || isDnsSpelling(host, false)) ? host : null;
  }
  // Bare patterns preserve the exact host spelling, including short numeric forms.
  return isDnsSpelling(first, false) ? first.toLowerCase() : null;
}

export function normalizeSiteDraft(input: string): string | null {
  const clean = trimWhitespace(input).replace(/^\/+/, "");
  if (!clean || whitespace.test(clean) || controlOrBackslash.test(clean)) return null;
  const pattern = clean.includes("://") ? clean : clean.replace(/\/+$/, "");
  if (pattern === "*") return "*";
  const wildcard = !pattern.includes("://") && pattern.startsWith("*.");
  const host = normalizeHost(wildcard ? pattern.slice(2) : pattern);
  if (host === null) return null;
  const result = wildcard ? `*.${host}` : host;
  if (result.length > maxPatternLength) {
    let count = 0;
    for (const _ of result) if (++count > maxPatternLength) return null;
  }
  return result;
}

export type SiteDraftResult =
  | { kind: "accepted"; pattern: string }
  | { kind: "invalid" }
  | { kind: "duplicate"; pattern: string };

export function validateSiteDraft(input: string, existing: readonly string[]): SiteDraftResult {
  const pattern = normalizeSiteDraft(input);
  if (pattern === null) return { kind: "invalid" };
  if (existing.some((item) => normalizeSiteDraft(item) === pattern)) {
    return { kind: "duplicate", pattern };
  }
  return { kind: "accepted", pattern };
}
