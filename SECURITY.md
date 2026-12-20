# Security policy

Report concerns privately through **Security → Report a vulnerability** on this repository. Include the commit, Windows version, expected behavior and a minimal example using synthetic paths. Keep personal folder lists, credentials and full scan reports out of public issues.

The maintained version is the latest main branch. Run the app as a standard user from a trusted location. Anyone who can modify the scheduled executable or local settings can change its behavior.

## Cleanup boundaries

- Scheduled checks collect metadata and show notifications. They never trigger recycling.
- Cleanup requires an allowed location, a supported folder name and project manifest, and explicit confirmation. Eligibility is checked again after confirmation.
- The app rejects network paths, traversal and reparse points in the selected path or its ancestors. It does not lock the folder or verify every descendant. Use cleanup only with trusted projects that are not changing during review.
- Windows handles recycling. Cancel any permanent deletion prompt. Maintain backups of important work.
