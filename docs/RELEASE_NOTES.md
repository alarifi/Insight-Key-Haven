# Internal release candidate

This private-repository candidate includes unified import with reviewable mappings and duplicate checks, and release-audit fixes for native-message logging, Windows fast unlock, portable backups and restore concurrency, exact browser-host matching, lock/clipboard cleanup, HTML export escaping and transactional permanent deletion of child records.

UI regressions repaired include app-account deletion command binding, password/license/secret reveal notifications, TOTP labels, and duplicate-cleanup badges. Security preferences for inactivity, clipboard clearing and Windows session lock are connected to runtime behavior. Unavailable automatic exit backup/update features are identified as unavailable rather than reported as successful.

Build/CI instructions, synthetic fixtures, private-source packaging and third-party dependency notices accompany the candidate. No public release, signing certificate, browser-store publication, deployed licensing verification or external security certification is implied.

Upgrade: retain known-good original vault files and backups; version 1 backups are not portable recovery. Re-enable fast unlock after upgrading. Treat historical native_host.log files as potentially sensitive; see SECURITY.md. The audit discovered and isolated a legacy test that wrote/deleted the default fast-unlock credential; users who relied on that shortcut may need to re-enable it. The database itself was not the target of that test.
