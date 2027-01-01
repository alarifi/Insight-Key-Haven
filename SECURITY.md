# Security and private release policy

Keep this repository private. Report suspected vulnerabilities privately to the repository owner using your internal channel; never attach a real vault, password, key, native-host log or plaintext export to an issue.

## Trust boundaries

The vault encrypts records and document payloads using AES-256-GCM. A random vault data key is wrapped using an Argon2id-derived key. Retain vault.meta.json with the database; use the supported version 2 backup workflow for portable recovery. An archive password does not replace the original vault master password.

Fast unlock is opt-in and uses Windows DPAPI CurrentUser. The Windows account, endpoint and running process remain trusted. Same-user malware, memory inspection, screenshots, clipboard observers and a compromised browser/extension are outside the cryptographic protection boundary. Unlocking grants the registered local extension access under the current local-session trust model; this is not a remote authentication service.

Native messaging does not log request/response payloads. **Historical versions may have created `%LOCALAPPDATA%/InsightKeyHaven/native_host.log` containing plaintext credentials.** This update does not inspect or erase that log. The owner should review its handling privately and remove any obsolete plaintext logs using their normal secure-data policy; consider changing credentials if that log was exposed.

Older fast-unlock blobs using a public-derived key are deliberately rejected without automatic migration. Re-enable fast unlock explicitly after upgrading. Version 1 database-only backups are kept intact but rejected by portable restore because they lack the wrapped-key metadata.

## Restore safety

Restore authenticates and validates the archive before file mutation. Repository admission closes, in-flight operations drain, the old session locks, and create/unlock/password-change operations are excluded during replacement. Ordinary I/O failures roll back staged moves. A sudden power/process failure is not a cross-file atomic transaction; retain separate known-good backups. Current implementation bounds the in-memory archive payload and refuses unsafe active-WAL snapshots.

## Exports and imports

Plaintext CSV/XLSX/JSON/XML/HTML/TXT exports contain secrets when requested. Masking a screen or an HTML reveal button is not file encryption. The HTML exporter encodes values into inert attributes/text, not JavaScript code. Do not publish real exports or import fixtures.

File parsing and classification are heuristic for arbitrary text. Explicitly review unknown products, recovery codes and conflicts. No cloud parser or automatic cloud fallback is used by unified import.

## Verification

Run the full Windows suite, extension tests, package hygiene checks, and isolated UI review before a release. Package vulnerability checks reflect the advisory database at run time and are not a complete security audit. Code review and regression evidence do not imply an external penetration test or formal certification.

Windows DPAPI reference: https://learn.microsoft.com/en-us/dotnet/standard/security/how-to-use-data-protection
