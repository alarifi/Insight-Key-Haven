# Contributing to the private repository

Use synthetic credentials and temporary AppPaths. Never read or overwrite the developer's default vault/auth/config in tests. Construct UserSettingsService with applySystemIntegration:false in tests; never modify startup registry entries. All fast-unlock tests must pass an explicit temporary auth directory.

Run `scripts/Build-And-Test.ps1 -NoLaunch` before review. Add a regression reproducing the actual defect before a fix. Keep UI properties/commands aligned with authored XAML, and test existing bindings for reveal/hide notifications. Do not suppress analyzers globally to make a build pass.

Keep backups, staging outputs, private examples and build artifacts out of Git. Use `scripts/Prepare-GitHub.ps1` for a reviewable allowlisted source kit, and `scripts/Build-Release.ps1` for portable runtime artifacts. Upload binaries as private release assets only after review. Do not grant an open-source license or change repository visibility without the owner's decision.
