export interface FolderNode {
	id: string;
	name: string;
	path: string;
	sizeGiB: number;
	weeklyDeltaGiB: number;
	fileCount: number;
	lastModified: string;
	category: 'system' | 'apps' | 'media' | 'dev' | 'downloads' | 'other';
	accent: 'blue' | 'sage' | 'yellow' | 'lavender' | 'neutral';
	regenerable?: {
		kind: string;
		manifest: string;
		restoreHint: string;
		supportedForCleanup: boolean;
		eligibleByDefault: boolean;
	};
	children?: FolderNode[];
}

export interface DriveInfo {
	id: 'C' | 'D';
	label: string;
	fileSystem: string;
	capacityGiB: number;
	usedGiB: number;
	availableGiB: number;
	weeklyGrowthGiB: number;
	thresholdGiB: number;
	root: FolderNode;
}

export interface HistoryPoint {
	date: string;
	label: string;
	usedGiB: number;
	availableGiB: number;
	note?: string;
}

export interface DuplicateGroup {
	id: string;
	hashPrefix: string;
	fullHashPreview: string;
	sizeMiB: number;
	copies: Array<{
		id: string;
		path: string;
		modified: string;
		recommendedKeep?: boolean;
	}>;
}

export interface RecentChangeItem {
	id: string;
	path: string;
	drive: 'C' | 'D';
	status: 'Grown' | 'New' | 'Shrunk' | 'Unchanged';
	previousGiB: number;
	currentGiB: number;
	deltaGiB: number;
}

/**
 * Single mathematically reconciled synthetic dataset for the Storage Watch simulator.
 * Total capacity: 1,000 GiB | Used: 588 GiB | Available: 412 GiB | Weekly growth: 14.6 GiB
 * Drive C: 500 GiB capacity (350 GiB used, 150 GiB available)
 * Drive D: 500 GiB capacity (238 GiB used, 262 GiB available)
 */
export function createInitialDrives(): DriveInfo[] {
	return [
		{
			id: 'C',
			label: 'Windows (C:)',
			fileSystem: 'NTFS',
			capacityGiB: 500,
			usedGiB: 350,
			availableGiB: 150,
			weeklyGrowthGiB: 8.4,
			thresholdGiB: 45,
			root: {
				id: 'c-root',
				name: 'C:\\',
				path: 'C:\\',
				sizeGiB: 350,
				weeklyDeltaGiB: 8.4,
				fileCount: 412840,
				lastModified: '2026-12-20',
				category: 'system',
				accent: 'blue',
				children: [
					{
						id: 'c-users',
						name: 'Users',
						path: 'C:\\Users',
						sizeGiB: 192,
						weeklyDeltaGiB: 6.2,
						fileCount: 168420,
						lastModified: '2026-12-20',
						category: 'media',
						accent: 'blue',
						children: [
							{
								id: 'c-users-downloads',
								name: 'Downloads',
								path: 'C:\\Users\\Sample\\Downloads',
								sizeGiB: 64,
								weeklyDeltaGiB: 3.1,
								fileCount: 312,
								lastModified: '2026-12-20',
								category: 'downloads',
								accent: 'yellow',
							},
							{
								id: 'c-users-videos',
								name: 'Videos',
								path: 'C:\\Users\\Sample\\Videos',
								sizeGiB: 58,
								weeklyDeltaGiB: 2.0,
								fileCount: 84,
								lastModified: '2026-12-19',
								category: 'media',
								accent: 'lavender',
							},
							{
								id: 'c-users-documents',
								name: 'Documents',
								path: 'C:\\Users\\Sample\\Documents',
								sizeGiB: 42,
								weeklyDeltaGiB: 0.7,
								fileCount: 4820,
								lastModified: '2026-12-18',
								category: 'other',
								accent: 'sage',
							},
							{
								id: 'c-users-appdata',
								name: 'AppData',
								path: 'C:\\Users\\Sample\\AppData',
								sizeGiB: 28,
								weeklyDeltaGiB: 0.4,
								fileCount: 163204,
								lastModified: '2026-12-20',
								category: 'apps',
								accent: 'neutral',
							},
						],
					},
					{
						id: 'c-programs',
						name: 'Program Files',
						path: 'C:\\Program Files',
						sizeGiB: 86,
						weeklyDeltaGiB: 1.5,
						fileCount: 121900,
						lastModified: '2026-12-19',
						category: 'apps',
						accent: 'sage',
					},
					{
						id: 'c-windows',
						name: 'Windows',
						path: 'C:\\Windows',
						sizeGiB: 48,
						weeklyDeltaGiB: 0.5,
						fileCount: 112400,
						lastModified: '2026-12-17',
						category: 'system',
						accent: 'neutral',
					},
					{
						id: 'c-programdata',
						name: 'ProgramData',
						path: 'C:\\ProgramData',
						sizeGiB: 24,
						weeklyDeltaGiB: 0.2,
						fileCount: 10120,
						lastModified: '2026-12-18',
						category: 'apps',
						accent: 'lavender',
					},
				],
			},
		},
		{
			id: 'D',
			label: 'Projects (D:)',
			fileSystem: 'NTFS',
			capacityGiB: 500,
			usedGiB: 238,
			availableGiB: 262,
			weeklyGrowthGiB: 6.2,
			thresholdGiB: 50,
			root: {
				id: 'd-root',
				name: 'D:\\',
				path: 'D:\\',
				sizeGiB: 238,
				weeklyDeltaGiB: 6.2,
				fileCount: 284910,
				lastModified: '2026-12-20',
				category: 'dev',
				accent: 'sage',
				children: [
					{
						id: 'd-projects',
						name: 'Projects',
						path: 'D:\\Projects',
						sizeGiB: 96,
						weeklyDeltaGiB: 4.8,
						fileCount: 264100,
						lastModified: '2026-12-20',
						category: 'dev',
						accent: 'lavender',
						children: [
							{
								id: 'd-sample-app',
								name: 'sample-app',
								path: 'D:\\Projects\\sample-app',
								sizeGiB: 16.4,
								weeklyDeltaGiB: 2.4,
								fileCount: 48210,
								lastModified: '2026-12-20',
								category: 'dev',
								accent: 'yellow',
								children: [
									{
										id: 'd-sample-app-node-modules',
										name: 'node_modules',
										path: 'D:\\Projects\\sample-app\\node_modules',
										sizeGiB: 2.4,
										weeklyDeltaGiB: 0.6,
										fileCount: 38420,
										lastModified: '2026-12-20',
										category: 'dev',
										accent: 'yellow',
										regenerable: {
											kind: 'JavaScript dependencies',
											manifest: 'package.json verified',
											restoreHint: 'Run pnpm install or npm install to restore packages.',
											supportedForCleanup: true,
											eligibleByDefault: true,
										},
									},
									{
										id: 'd-sample-app-next',
										name: '.next',
										path: 'D:\\Projects\\sample-app\\.next',
										sizeGiB: 1.8,
										weeklyDeltaGiB: 0.9,
										fileCount: 1620,
										lastModified: '2026-12-20',
										category: 'dev',
										accent: 'lavender',
										regenerable: {
											kind: 'Next.js build cache',
											manifest: 'package.json verified',
											restoreHint: 'Rebuilt automatically the next time you run build or dev.',
											supportedForCleanup: true,
											eligibleByDefault: true,
										},
									},
									{
										id: 'd-sample-app-assets',
										name: 'assets',
										path: 'D:\\Projects\\sample-app\\assets',
										sizeGiB: 12.2,
										weeklyDeltaGiB: 0.9,
										fileCount: 8170,
										lastModified: '2026-12-19',
										category: 'media',
										accent: 'blue',
									},
								],
							},
							{
								id: 'd-rust-cli',
								name: 'rust-cli',
								path: 'D:\\Projects\\rust-cli',
								sizeGiB: 28.6,
								weeklyDeltaGiB: 1.6,
								fileCount: 64120,
								lastModified: '2026-12-19',
								category: 'dev',
								accent: 'blue',
								children: [
									{
										id: 'd-rust-cli-target',
										name: 'target',
										path: 'D:\\Projects\\rust-cli\\target',
										sizeGiB: 11.4,
										weeklyDeltaGiB: 1.4,
										fileCount: 52180,
										lastModified: '2026-12-19',
										category: 'dev',
										accent: 'yellow',
										regenerable: {
											kind: 'Rust build artifacts',
											manifest: 'Cargo.toml verified',
											restoreHint: 'Recompiled when you run cargo build.',
											supportedForCleanup: true,
											eligibleByDefault: true,
										},
									},
									{
										id: 'd-rust-cli-src',
										name: 'src',
										path: 'D:\\Projects\\rust-cli\\src',
										sizeGiB: 17.2,
										weeklyDeltaGiB: 0.2,
										fileCount: 11940,
										lastModified: '2026-12-18',
										category: 'dev',
										accent: 'sage',
									},
								],
							},
							{
								id: 'd-other-repos',
								name: 'workspaces',
								path: 'D:\\Projects\\workspaces',
								sizeGiB: 51,
								weeklyDeltaGiB: 0.8,
								fileCount: 151770,
								lastModified: '2026-12-18',
								category: 'dev',
								accent: 'sage',
							},
						],
					},
					{
						id: 'd-media',
						name: 'Media Archive',
						path: 'D:\\Media Archive',
						sizeGiB: 84,
						weeklyDeltaGiB: 1.0,
						fileCount: 12400,
						lastModified: '2026-12-15',
						category: 'media',
						accent: 'blue',
					},
					{
						id: 'd-backups',
						name: 'Backups',
						path: 'D:\\Backups',
						sizeGiB: 58,
						weeklyDeltaGiB: 0.4,
						fileCount: 8410,
						lastModified: '2026-12-14',
						category: 'other',
						accent: 'neutral',
					},
				],
			},
		},
	];
}

export const HISTORY_SERIES: Record<'7d' | '30d' | '90d', HistoryPoint[]> = {
	'7d': [
		{ date: '2026-12-14', label: 'Mon', usedGiB: 573.4, availableGiB: 426.6 },
		{ date: '2026-12-15', label: 'Tue', usedGiB: 575.1, availableGiB: 424.9 },
		{ date: '2026-12-16', label: 'Wed', usedGiB: 578.0, availableGiB: 422.0, note: 'Project dependencies updated' },
		{ date: '2026-12-17', label: 'Thu', usedGiB: 580.4, availableGiB: 419.6 },
		{ date: '2026-12-18', label: 'Fri', usedGiB: 583.8, availableGiB: 416.2, note: 'Video exports saved' },
		{ date: '2026-12-19', label: 'Sat', usedGiB: 585.9, availableGiB: 414.1 },
		{ date: '2026-12-20', label: 'Sun', usedGiB: 588.0, availableGiB: 412.0, note: 'Latest snapshot' },
	],
	'30d': [
		{ date: '2026-11-21', label: 'Nov 21', usedGiB: 541.2, availableGiB: 458.8 },
		{ date: '2026-11-26', label: 'Nov 26', usedGiB: 548.5, availableGiB: 451.5 },
		{ date: '2026-12-01', label: 'Dec 1', usedGiB: 556.0, availableGiB: 444.0, note: 'New repo cloned' },
		{ date: '2026-12-06', label: 'Dec 6', usedGiB: 562.8, availableGiB: 437.2 },
		{ date: '2026-12-11', label: 'Dec 11', usedGiB: 570.1, availableGiB: 429.9 },
		{ date: '2026-12-16', label: 'Dec 16', usedGiB: 578.0, availableGiB: 422.0 },
		{ date: '2026-12-20', label: 'Dec 20', usedGiB: 588.0, availableGiB: 412.0, note: 'Latest snapshot' },
	],
	'90d': [
		{ date: '2026-09-22', label: 'Sep 22', usedGiB: 486.0, availableGiB: 514.0 },
		{ date: '2026-10-08', label: 'Oct 8', usedGiB: 502.4, availableGiB: 497.6 },
		{ date: '2026-10-24', label: 'Oct 24', usedGiB: 519.2, availableGiB: 480.8, note: 'Archive imports' },
		{ date: '2026-11-09', label: 'Nov 9', usedGiB: 531.6, availableGiB: 468.4 },
		{ date: '2026-11-25', label: 'Nov 25', usedGiB: 547.0, availableGiB: 453.0 },
		{ date: '2026-12-10', label: 'Dec 10', usedGiB: 568.5, availableGiB: 431.5 },
		{ date: '2026-12-20', label: 'Dec 20', usedGiB: 588.0, availableGiB: 412.0, note: 'Latest snapshot' },
	],
};

export const RECENT_CHANGES: RecentChangeItem[] = [
	{
		id: 'chg-1',
		path: 'C:\\Users\\Sample\\Downloads',
		drive: 'C',
		status: 'Grown',
		previousGiB: 60.9,
		currentGiB: 64.0,
		deltaGiB: 3.1,
	},
	{
		id: 'chg-2',
		path: 'D:\\Projects\\sample-app',
		drive: 'D',
		status: 'Grown',
		previousGiB: 14.0,
		currentGiB: 16.4,
		deltaGiB: 2.4,
	},
	{
		id: 'chg-3',
		path: 'C:\\Users\\Sample\\Videos',
		drive: 'C',
		status: 'Grown',
		previousGiB: 56.0,
		currentGiB: 58.0,
		deltaGiB: 2.0,
	},
	{
		id: 'chg-4',
		path: 'D:\\Projects\\rust-cli\\target',
		drive: 'D',
		status: 'Grown',
		previousGiB: 10.0,
		currentGiB: 11.4,
		deltaGiB: 1.4,
	},
	{
		id: 'chg-5',
		path: 'D:\\Projects\\sample-app\\.next',
		drive: 'D',
		status: 'New',
		previousGiB: 0.9,
		currentGiB: 1.8,
		deltaGiB: 0.9,
	},
	{
		id: 'chg-6',
		path: 'D:\\Backups',
		drive: 'D',
		status: 'Shrunk',
		previousGiB: 58.8,
		currentGiB: 58.0,
		deltaGiB: -0.8,
	},
];

export const DUPLICATE_GROUPS: DuplicateGroup[] = [
	{
		id: 'dup-1',
		hashPrefix: 'a8f3…c19e',
		fullHashPreview: 'a8f39b024e1178c5d2094f661a2b3c4d5e6f7a8b9c0d1e2f3a4b5c6d7e8fc19e',
		sizeMiB: 418,
		copies: [
			{
				id: 'dup-1-a',
				path: 'C:\\Users\\Sample\\Downloads\\product-walkthrough-final.mp4',
				modified: '2026-12-12',
				recommendedKeep: true,
			},
			{
				id: 'dup-1-b',
				path: 'D:\\Media Archive\\Exports\\product-walkthrough-final (1).mp4',
				modified: '2026-12-14',
			},
		],
	},
	{
		id: 'dup-2',
		hashPrefix: '4d12…770a',
		fullHashPreview: '4d12c088a1b2c3d4e5f60718293a4b5c6d7e8f90123456789abcdef01234770a',
		sizeMiB: 196,
		copies: [
			{
				id: 'dup-2-a',
				path: 'D:\\Projects\\sample-app\\assets\\sample-dataset.zip',
				modified: '2026-11-28',
				recommendedKeep: true,
			},
			{
				id: 'dup-2-b',
				path: 'C:\\Users\\Sample\\Downloads\\sample-dataset.zip',
				modified: '2026-11-28',
			},
			{
				id: 'dup-2-c',
				path: 'D:\\Backups\\sample-dataset-copy.zip',
				modified: '2026-12-03',
			},
		],
	},
];

export const DEVELOPER_ARTIFACTS = [
	{
		id: 'dev-node-modules',
		name: 'node_modules',
		ecosystem: 'JavaScript / TypeScript',
		samplePath: 'D:\\Projects\\sample-app\\node_modules',
		sizeGiB: 2.4,
		manifest: 'package.json',
		regenerable: true,
		supported: true,
		contents: 'Installed npm/pnpm/yarn dependencies and nested package trees.',
		restore: 'Run pnpm install or npm install inside the project root.',
	},
	{
		id: 'dev-target',
		name: 'target',
		ecosystem: 'Rust',
		samplePath: 'D:\\Projects\\rust-cli\\target',
		sizeGiB: 11.4,
		manifest: 'Cargo.toml',
		regenerable: true,
		supported: true,
		contents: 'Compiled Rust binaries, intermediate object files, and crate build caches.',
		restore: 'Run cargo build (or cargo check) to rebuild artifacts as needed.',
	},
	{
		id: 'dev-next',
		name: '.next',
		ecosystem: 'Next.js',
		samplePath: 'D:\\Projects\\sample-app\\.next',
		sizeGiB: 1.8,
		manifest: 'package.json',
		regenerable: true,
		supported: true,
		contents: 'Compiled server/client bundles, route caches, and incremental build output.',
		restore: 'Rebuilt automatically the next time you run your dev server or build script.',
	},
	{
		id: 'dev-other-artifacts',
		name: 'Build artifacts',
		ecosystem: '.NET / Android / Docker',
		samplePath: 'Various detected directories',
		sizeGiB: 6.8,
		manifest: 'Inspection only',
		regenerable: true,
		supported: false,
		contents: 'Examples include Gradle caches, SDK images, bin/obj folders, and container layers.',
		restore: 'Storage Watch surfaces these for manual inspection; only verified allowlisted node_modules, .next, and target folders support guided Recycle Bin cleanup.',
	},
] as const;

export const STORAGE_DEPLETION_TIMELINE = [
	{
		id: 'mon',
		day: 'Monday',
		freeGiB: 50,
		changeGiB: 0,
		note: 'Starting baseline after clearing old downloads.',
		barPercent: 100,
	},
	{
		id: 'wed',
		day: 'Wednesday',
		freeGiB: 31,
		changeGiB: -19,
		note: 'New project dependencies and video exports added.',
		barPercent: 62,
	},
	{
		id: 'fri',
		day: 'Friday',
		freeGiB: 18,
		changeGiB: -13,
		note: 'Compiled build caches grew across two workspaces.',
		barPercent: 36,
	},
	{
		id: 'today',
		day: 'Today',
		freeGiB: 5,
		changeGiB: -13,
		note: 'Low-space warning triggered (below threshold).',
		barPercent: 10,
	},
] as const;

export function reconcileTotals(drives: readonly DriveInfo[]) {
	const capacityGiB = drives.reduce((sum, d) => sum + d.capacityGiB, 0);
	const usedGiB = drives.reduce((sum, d) => sum + d.usedGiB, 0);
	const availableGiB = drives.reduce((sum, d) => sum + d.availableGiB, 0);
	const weeklyGrowthGiB = Number(
		drives.reduce((sum, d) => sum + d.weeklyGrowthGiB, 0).toFixed(1),
	);
	return { capacityGiB, usedGiB, availableGiB, weeklyGrowthGiB };
}

export function flattenEligibleCleanupFolders(drives: readonly DriveInfo[]): FolderNode[] {
	const results: FolderNode[] = [];
	function walk(node: FolderNode) {
		if (node.regenerable?.supportedForCleanup) {
			results.push(node);
		}
		node.children?.forEach(walk);
	}
	drives.forEach((d) => walk(d.root));
	return results;
}

export function calculateDuplicateSavingsMiB(groups: readonly DuplicateGroup[]): number {
	return groups.reduce((total, group) => {
		const redundantCopies = Math.max(0, group.copies.length - 1);
		return total + redundantCopies * group.sizeMiB;
	}, 0);
}
