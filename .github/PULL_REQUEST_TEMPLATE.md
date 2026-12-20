## Summary

Briefly explain what changed and why.

## Related issue

Closes #

## Type of change

- [ ] Bug fix
- [ ] Enhancement / new feature
- [ ] Documentation
- [ ] Tests / CI
- [ ] Refactor

## Checklist

- [ ] Changes stay focused and scanning remains independent of cleanup.
- [ ] Read-only defaults and explicit confirmation (default **No**) are preserved for any cleanup path.
- [ ] `.\build.ps1 -Test` passes locally in Windows PowerShell 5.1.
- [ ] Regression tests added or updated for scanner or policy changes (using temporary fixtures and simulated actions).
- [ ] `git diff --check` is clean and no reports, local config, executables, or credentials are staged.
- [ ] No personal paths, usernames, emails, or real scan reports appear in code, tests, or documentation.

## Verification

List the steps used to verify the change (include manual UI verification steps using sample data if UI changed).
