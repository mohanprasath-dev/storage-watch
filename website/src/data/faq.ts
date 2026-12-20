export interface FaqItem {
	id: string;
	question: string;
	answer: string;
}

export const FAQ_ITEMS: readonly FaqItem[] = [
	{
		id: 'is-it-free',
		question: 'Is Storage Watch completely free?',
		answer:
			'Yes. Storage Watch is free and open source under the MIT License. There are no subscriptions, paid tiers, ads, or license keys.',
	},
	{
		id: 'automatic-deletion',
		question: 'Will Storage Watch delete files automatically?',
		answer:
			'No. Scans and scheduled checks are strictly read-only. Cleanup requires adding a project folder to your allowlist (cleanup-roots.txt), passing manifest validation, and confirming an explicit dialog whose default button is Cancel.',
	},
	{
		id: 'upload-files',
		question: 'Does Storage Watch upload my files?',
		answer:
			'No. The desktop application has no account system, no cloud backend, and no telemetry. All reports and settings stay on your PC in %LOCALAPPDATA%\\StorageWatch\\Reports (or beside the executable if you create a StorageWatch.portable file). Note that this website itself is hosted on GitHub Pages and download links point to GitHub Releases.',
	},
	{
		id: 'why-drive-full',
		question: 'How do I find out why my drive is full?',
		answer:
			'Run a scan from Overview, then open Storage Explorer to inspect folders in a proportional treemap, sort largest files, filter by file type, or review Recent Changes to see which folders grew since your previous snapshot.',
	},
	{
		id: 'multiple-drives',
		question: 'Can I monitor more than one drive?',
		answer:
			'Yes. You can choose which ready fixed drives to scan and track in onboarding or in Settings → Monitoring. Each drive shows its own capacity, used space, available space, and low-space threshold alert.',
	},
	{
		id: 'recycle-bin',
		question: 'What happens when I send a folder to the Recycle Bin?',
		answer:
			'Storage Watch delegates the move to the standard Windows Recycle Bin and never empties it automatically. Space occupied by items in the Recycle Bin is not freed on disk until you empty the Recycle Bin yourself. If Windows warns that an item is too large for the Recycle Bin, cancel that prompt to keep your files.',
	},
	{
		id: 'admin-permissions',
		question: 'Do I need administrator permissions?',
		answer:
			'No. Extract the portable ZIP to a folder you can write to and run StorageWatch.exe as a standard Windows user. Even optional scheduled checks register with Interactive logon and Limited run level.',
	},
	{
		id: 'offline',
		question: 'Does Storage Watch work without an internet connection?',
		answer:
			'Yes. Storage Watch works completely offline. Typography, icons, help articles, and brand assets are bundled directly inside the portable package, and the app never connects to the internet.',
	},
	{
		id: 'smartscreen',
		question: 'Why does Windows show a SmartScreen warning?',
		answer:
			'The open-source release build is not code-signed with a commercial certificate, so Windows SmartScreen may show an unrecognized app notice on first launch. Verify the ZIP checksum against SHA256SUMS.txt on the GitHub release page before running it.',
	},
	{
		id: 'how-to-update',
		question: 'How do I update Storage Watch?',
		answer:
			'Download the latest portable ZIP from GitHub Releases, verify its SHA-256 checksum, close Storage Watch, and replace StorageWatch.exe along with the brand/, fonts/, and schedule.ps1 files in your existing folder. Existing configuration and history files are preserved automatically.',
	},
];
