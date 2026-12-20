# Contributing

Open a focused issue or pull request with the problem, expected outcome and steps to verify it. Use synthetic paths and redact personal data. Follow [the security policy](SECURITY.md) for sensitive reports.

1. Create a topic branch from main.
2. Keep scanning independent of cleanup. Preserve read-only defaults and confirmation for every recycle request.
3. Run `.\build.ps1 -Test` in Windows PowerShell. Add regression tests for changes to the scanner or policy. Use temporary fixtures and simulated actions.
4. Run `git diff --check` and review the staged file list. Exclude reports, local configuration, executables and credentials.
5. Submit focused commits. For UI changes, include manual verification steps using sample data.

The Windows workflow builds with warnings treated as errors and runs the fixture suite. Changes are distributed under the project's MIT license.
