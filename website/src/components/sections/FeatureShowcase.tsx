import { useState } from 'react';
import {
	ChevronDown,
	ChevronRight,
	Copy,
	Folder,
	HardDrive,
	History,
	ShieldCheck,
	Terminal,
} from 'lucide-react';
import {
	DEVELOPER_ARTIFACTS,
	DUPLICATE_GROUPS,
	HISTORY_SERIES,
} from '@/data/simulator-data';
import { formatGiB, formatMiB } from '@/lib/format';

type TreemapNode = {
	id: string;
	name: string;
	sizeGiB: number;
	span: string;
	tone: string;
	children?: { name: string; sizeGiB: number; share: string }[];
};

const TREEMAP_ROOT: TreemapNode[] = [
	{
		id: 'users',
		name: 'Users',
		sizeGiB: 192,
		span: 'col-span-7 row-span-2',
		tone: 'bg-white/85',
		children: [
			{ name: 'Downloads', sizeGiB: 64, share: '33%' },
			{ name: 'Videos', sizeGiB: 58, share: '30%' },
			{ name: 'Documents', sizeGiB: 42, share: '22%' },
			{ name: 'AppData', sizeGiB: 28, share: '15%' },
		],
	},
	{
		id: 'programs',
		name: 'Program Files',
		sizeGiB: 86,
		span: 'col-span-5 row-span-1',
		tone: 'bg-white/65',
		children: [
			{ name: 'Developer Tools', sizeGiB: 38, share: '44%' },
			{ name: 'Creative Apps', sizeGiB: 29, share: '34%' },
			{ name: 'Utilities', sizeGiB: 19, share: '22%' },
		],
	},
	{
		id: 'windows',
		name: 'Windows',
		sizeGiB: 48,
		span: 'col-span-3 row-span-1',
		tone: 'bg-white/55',
	},
	{
		id: 'programdata',
		name: 'ProgramData',
		sizeGiB: 24,
		span: 'col-span-2 row-span-1',
		tone: 'bg-white/45',
	},
];

const DRIVE_SCENARIOS = {
	healthy: {
		label: 'Healthy drives',
		drives: [
			{ letter: 'C:', used: 350, total: 500, status: 'Normal', pct: 70 },
			{ letter: 'D:', used: 238, total: 500, status: 'Normal', pct: 48 },
		],
	},
	low: {
		label: 'Low space alert',
		drives: [
			{ letter: 'C:', used: 468, total: 500, status: 'Low space (32 GiB free)', pct: 93.6 },
			{ letter: 'D:', used: 238, total: 500, status: 'Normal', pct: 48 },
		],
	},
} as const;

export function FeatureShowcase() {
	const [selectedTile, setSelectedTile] = useState<TreemapNode>(TREEMAP_ROOT[0]);
	const [drilledInto, setDrilledInto] = useState<TreemapNode | null>(null);
	const [driveScenario, setDriveScenario] = useState<'healthy' | 'low'>('healthy');
	const [historyRange, setHistoryRange] = useState<'7d' | '30d' | '90d'>('30d');
	const [recoveryStep, setRecoveryStep] = useState<0 | 1 | 2>(0);
	const [selectedDupId, setSelectedDupId] = useState<string>(DUPLICATE_GROUPS[0].id);
	const [expandedDevId, setExpandedDevId] = useState<string>(DEVELOPER_ARTIFACTS[0].id);

	const series = HISTORY_SERIES[historyRange];
	const minVal = Math.min(...series.map((p) => p.usedGiB)) - 10;
	const maxVal = Math.max(...series.map((p) => p.usedGiB)) + 10;
	const chartPath = series
		.map((pt, i) => {
			const x = 14 + (i / (series.length - 1)) * 312;
			const y = 92 - ((pt.usedGiB - minVal) / (maxVal - minVal)) * 70;
			return `${i === 0 ? 'M' : 'L'} ${x.toFixed(1)} ${y.toFixed(1)}`;
		})
		.join(' ');

	const activeDup =
		DUPLICATE_GROUPS.find((g) => g.id === selectedDupId) ?? DUPLICATE_GROUPS[0];

	return (
		<section id="features" className="sw-section">
			<div className="sw-container">
				<div className="max-w-3xl mb-12 md:mb-16">
					<p className="m-0 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-muted)] mb-3">
						Features
					</p>
					<h2
						className="m-0 font-medium leading-[1.06] tracking-[-0.03em] text-[var(--text-primary)]"
						style={{ fontSize: 'var(--sw-text-section)' }}
					>
						Understand your storage.
						<br />
						Down to the folder.
					</h2>
				</div>

				<div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
					{/* Feature A — Storage Explorer (Powder Blue) */}
					<article className="lg:col-span-7 sw-pastel-blue rounded-[28px] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div className="flex items-start justify-between gap-4">
							<div>
								<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] opacity-75 mb-2">
									<Folder size={14} aria-hidden="true" />
									Storage Explorer
								</div>
								<h3
									className="m-0 font-medium tracking-[-0.025em]"
									style={{ fontSize: 'var(--sw-text-feature)' }}
								>
									See what takes up space at a glance
								</h3>
								<p className="m-0 mt-2 text-[0.95rem] leading-relaxed opacity-80 max-w-xl">
									Browse a proportional treemap, click a folder to inspect its size, and drill down through breadcrumbs.
								</p>
							</div>
						</div>

						<div className="rounded-[18px] bg-white/45 border border-black/10 p-4">
							<div className="flex flex-wrap items-center justify-between gap-2 mb-3 font-mono text-xs">
								<div className="flex items-center gap-1.5">
									<button
										type="button"
										onClick={() => setDrilledInto(null)}
										className="underline-offset-2 hover:underline bg-transparent border-0 p-0 font-mono text-xs cursor-pointer text-[#191A1D]"
									>
										C:\
									</button>
									{drilledInto && (
										<>
											<ChevronRight size={12} aria-hidden="true" />
											<span className="font-semibold">{drilledInto.name}</span>
										</>
									)}
								</div>
								<span>
									{drilledInto
										? formatGiB(drilledInto.sizeGiB)
										: `${selectedTile.name}: ${formatGiB(selectedTile.sizeGiB)}`}
								</span>
							</div>

							{!drilledInto ? (
								<div className="grid grid-cols-12 grid-rows-2 gap-2 h-44">
									{TREEMAP_ROOT.map((node) => {
										const isActive = selectedTile.id === node.id;
										return (
											<button
												key={node.id}
												type="button"
												onClick={() => {
													setSelectedTile(node);
													if (node.children) setDrilledInto(node);
												}}
												onFocus={() => setSelectedTile(node)}
												className={`${node.span} ${node.tone} rounded-[12px] p-3 text-left flex flex-col justify-between border transition-all cursor-pointer text-[#191A1D] ${
													isActive
														? 'border-[#191A1D] shadow-sm'
														: 'border-black/10 hover:border-black/30'
												}`}
											>
												<span className="text-xs font-semibold truncate">{node.name}</span>
												<span className="font-mono text-xs opacity-75">
													{formatGiB(node.sizeGiB)}
												</span>
											</button>
										);
									})}
								</div>
							) : (
								<div className="space-y-2 min-h-44">
									{drilledInto.children?.map((child) => (
										<div
											key={child.name}
											className="flex items-center justify-between rounded-[10px] bg-white/80 border border-black/10 px-3 py-2.5 text-xs"
										>
											<span className="font-medium text-[#191A1D]">{child.name}</span>
											<div className="flex items-center gap-3 font-mono">
												<span className="opacity-65">{child.share}</span>
												<span className="font-semibold">{formatGiB(child.sizeGiB)}</span>
											</div>
										</div>
									))}
									<button
										type="button"
										onClick={() => setDrilledInto(null)}
										className="mt-2 rounded-lg bg-[#191A1D] text-white px-3 py-1.5 text-xs font-medium border-0 cursor-pointer"
									>
										← Back to C:\
									</button>
								</div>
							)}
						</div>
					</article>

					{/* Feature B — Drive Monitoring (Soft Sage) */}
					<article className="lg:col-span-5 sw-pastel-sage rounded-[28px] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div>
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] opacity-75 mb-2">
								<HardDrive size={14} aria-hidden="true" />
								Drive Monitoring
							</div>
							<h3
								className="m-0 font-medium tracking-[-0.025em]"
								style={{ fontSize: 'var(--sw-text-feature)' }}
							>
								Scheduled checks, quiet alerts
							</h3>
							<p className="m-0 mt-2 text-[0.95rem] leading-relaxed opacity-80">
								Monitor multiple fixed drives on an optional schedule and get notified before free space runs tight.
							</p>
						</div>

						<div className="rounded-[18px] bg-white/55 border border-black/10 p-4 space-y-4">
							<div className="flex gap-1.5" role="group" aria-label="Sample drive state">
								{(['healthy', 'low'] as const).map((key) => (
									<button
										key={key}
										type="button"
										onClick={() => setDriveScenario(key)}
										aria-pressed={driveScenario === key}
										className={`rounded-lg px-3 py-1.5 text-xs font-medium border cursor-pointer transition-colors ${
											driveScenario === key
												? 'bg-[#191A1D] text-white border-[#191A1D]'
												: 'bg-white/70 text-[#191A1D] border-black/10 hover:bg-white'
										}`}
									>
										{DRIVE_SCENARIOS[key].label}
									</button>
								))}
							</div>

							<div className="space-y-3">
								{DRIVE_SCENARIOS[driveScenario].drives.map((d) => {
									const isAlert = d.pct > 85;
									return (
										<div key={d.letter} className="space-y-1.5">
											<div className="flex items-center justify-between text-xs font-mono">
												<span className="font-semibold">{d.letter}</span>
												<span className={isAlert ? 'text-[#755000] font-semibold' : 'opacity-75'}>
													{d.status}
												</span>
											</div>
											<div className="h-2.5 rounded-full bg-black/10 overflow-hidden">
												<div
													className="h-full rounded-full transition-all duration-500"
													style={{
														width: `${d.pct}%`,
														backgroundColor: isAlert ? '#9A6700' : '#2E5937',
													}}
												/>
											</div>
											<div className="text-[11px] font-mono opacity-70">
												{d.used} GiB used of {d.total} GiB ({d.pct}%)
											</div>
										</div>
									);
								})}
							</div>
						</div>
					</article>

					{/* Feature C — Storage History (Mist Lavender) */}
					<article className="lg:col-span-5 sw-pastel-lavender rounded-[28px] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div>
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] opacity-75 mb-2">
								<History size={14} aria-hidden="true" />
								Storage History
							</div>
							<h3
								className="m-0 font-medium tracking-[-0.025em]"
								style={{ fontSize: 'var(--sw-text-feature)' }}
							>
								Track growth across snapshots
							</h3>
							<p className="m-0 mt-2 text-[0.95rem] leading-relaxed opacity-80">
								Compare past scans to spot steadily growing folders before they fill the drive.
							</p>
						</div>

						<div className="rounded-[18px] bg-white/55 border border-black/10 p-4 space-y-3">
							<div className="flex items-center justify-between gap-2">
								<div className="flex gap-1" role="group" aria-label="History date range">
									{(['7d', '30d', '90d'] as const).map((r) => (
										<button
											key={r}
											type="button"
											onClick={() => setHistoryRange(r)}
											aria-pressed={historyRange === r}
											className={`rounded-md px-2.5 py-1 font-mono text-[11px] font-medium border cursor-pointer ${
												historyRange === r
													? 'bg-[#191A1D] text-white border-[#191A1D]'
													: 'bg-white/70 text-[#191A1D] border-black/10'
											}`}
										>
											{r}
										</button>
									))}
								</div>
								<span className="font-mono text-[11px] opacity-75">
									+{formatGiB(Number((series[series.length - 1].usedGiB - series[0].usedGiB).toFixed(1)))}
								</span>
							</div>
							<svg
								viewBox="0 0 340 108"
								className="w-full h-auto"
								role="img"
								aria-label={`Sample storage history chart over ${historyRange}`}
							>
								<line x1="14" y1="22" x2="326" y2="22" stroke="rgba(25,26,29,0.1)" strokeDasharray="3 3" />
								<line x1="14" y1="58" x2="326" y2="58" stroke="rgba(25,26,29,0.1)" strokeDasharray="3 3" />
								<line x1="14" y1="92" x2="326" y2="92" stroke="rgba(25,26,29,0.18)" />
								<path
									d={chartPath}
									fill="none"
									stroke="#3A2A4F"
									strokeWidth="2.4"
									strokeLinecap="round"
									strokeLinejoin="round"
								/>
							</svg>
						</div>
					</article>

					{/* Feature D — Guided Recovery (Neutral + Butter Yellow highlight) */}
					<article className="lg:col-span-7 rounded-[28px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div>
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] text-[var(--text-muted)] mb-2">
								<ShieldCheck size={14} aria-hidden="true" />
								Guided Recovery
							</div>
							<h3
								className="m-0 font-medium tracking-[-0.025em] text-[var(--text-primary)]"
								style={{ fontSize: 'var(--sw-text-feature)' }}
							>
								Reclaim regenerable folders on your terms
							</h3>
							<p className="m-0 mt-2 text-[0.95rem] leading-relaxed text-[var(--text-secondary)] max-w-xl">
								Storage Watch only offers guided cleanup for explicitly allowlisted regenerable folders (like verified <code className="text-[0.85em]">node_modules</code>, <code className="text-[0.85em]">.next</code>, and <code className="text-[0.85em]">target</code>)—never automatic browser or system deletion.
							</p>
						</div>

						<div className="rounded-[18px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/60 p-4 space-y-4">
							<div className="flex flex-wrap gap-2">
								{(['1. Findings', '2. Review eligibility', '3. Confirm Recycle Bin'] as const).map(
									(label, i) => (
										<button
											key={label}
											type="button"
											onClick={() => setRecoveryStep(i as 0 | 1 | 2)}
											aria-pressed={recoveryStep === i}
											className={`rounded-lg px-3 py-1.5 text-xs font-medium border cursor-pointer transition-colors ${
												recoveryStep === i
													? 'sw-pastel-yellow border-[#D1B44D]'
													: 'bg-[var(--bg-surface)] text-[var(--text-secondary)] border-[var(--border-default)]'
											}`}
										>
											{label}
										</button>
									),
								)}
							</div>

							<div className="rounded-[12px] bg-[var(--bg-surface)] border border-[var(--border-default)] p-4 text-sm text-[var(--text-primary)]">
								{recoveryStep === 0 && (
									<div className="flex flex-wrap items-center justify-between gap-2">
										<div>
											<div className="font-mono text-xs font-semibold">D:\Projects\sample-app\node_modules</div>
											<div className="text-xs text-[var(--text-secondary)] mt-0.5">
												Manifest found: package.json · Regenerable JS dependencies
											</div>
										</div>
										<span className="font-mono text-xs font-semibold sw-pastel-yellow px-2.5 py-1 rounded-md">
											2.4 GiB
										</span>
									</div>
								)}
								{recoveryStep === 1 && (
									<ul className="m-0 pl-4 space-y-1 text-xs text-[var(--text-secondary)]">
										<li>Path explicitly listed in <code className="text-[var(--text-primary)]">cleanup-roots.txt</code></li>
										<li>Parent directory contains <code className="text-[var(--text-primary)]">package.json</code></li>
										<li>No symlink or reparse-point ancestors detected</li>
									</ul>
								)}
								{recoveryStep === 2 && (
									<div className="flex flex-wrap items-center justify-between gap-3">
										<p className="m-0 text-xs text-[var(--text-secondary)]">
											Sent to the Windows Recycle Bin only. Default dialog focus stays on <strong className="text-[var(--text-primary)]">Cancel</strong>.
										</p>
										<span className="rounded-md bg-[var(--bg-secondary)] px-2.5 py-1 font-mono text-[11px] text-[var(--text-primary)] border border-[var(--border-default)]">
											Default: Cancel
										</span>
									</div>
								)}
							</div>
						</div>
					</article>

					{/* Feature E — Duplicate Finder */}
					<article className="lg:col-span-6 rounded-[28px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div>
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] text-[var(--text-muted)] mb-2">
								<Copy size={14} aria-hidden="true" />
								Duplicate Finder
							</div>
							<h3
								className="m-0 font-medium tracking-[-0.025em] text-[var(--text-primary)]"
								style={{ fontSize: 'var(--sw-text-feature)' }}
							>
								Exact duplicates via staged hashing
							</h3>
							<p className="m-0 mt-2 text-[0.95rem] leading-relaxed text-[var(--text-secondary)]">
								Opt-in SHA-256 verification groups byte-identical files for review. Duplicates are never deleted automatically.
							</p>
						</div>

						<div className="space-y-3">
							<div className="flex flex-wrap gap-2">
								{DUPLICATE_GROUPS.map((group) => (
									<button
										key={group.id}
										type="button"
										onClick={() => setSelectedDupId(group.id)}
										aria-pressed={activeDup.id === group.id}
										className={`rounded-lg px-3 py-1.5 font-mono text-xs border cursor-pointer ${
											activeDup.id === group.id
												? 'bg-[var(--btn-primary-bg)] text-[var(--btn-primary-fg)] border-transparent'
												: 'bg-[var(--bg-secondary)] text-[var(--text-secondary)] border-[var(--border-default)]'
										}`}
									>
										{group.hashPrefix} · {formatMiB(group.sizeMiB)}
									</button>
								))}
							</div>
							<div className="rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/50 p-3.5 space-y-2">
								{activeDup.copies.map((copy) => (
									<div
										key={copy.id}
										className="flex items-center justify-between gap-2 rounded-lg bg-[var(--bg-surface)] px-3 py-2 border border-[var(--border-default)] text-xs"
									>
										<span className="font-mono text-[var(--text-primary)] truncate">{copy.path}</span>
										<span className="shrink-0 font-mono text-[10px] px-2 py-0.5 rounded bg-[var(--bg-secondary)] text-[var(--text-muted)]">
											{copy.recommendedKeep ? 'Sample keep' : copy.modified}
										</span>
									</div>
								))}
							</div>
						</div>
					</article>

					{/* Feature F — Developer Storage */}
					<article className="lg:col-span-6 rounded-[28px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 flex flex-col justify-between gap-6">
						<div>
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.06em] text-[var(--text-muted)] mb-2">
								<Terminal size={14} aria-hidden="true" />
								Developer Storage
							</div>
							<h3
								className="m-0 font-medium tracking-[-0.025em] text-[var(--text-primary)]"
								style={{ fontSize: 'var(--sw-text-feature)' }}
							>
								Built for codebases and build caches
							</h3>
							<p className="m-0 mt-2 text-[0.95rem] leading-relaxed text-[var(--text-secondary)]">
								Inspect common project folders, see what they contain, and check whether guided cleanup is supported.
							</p>
						</div>

						<div className="divide-y divide-[var(--border-default)] rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/40 overflow-hidden">
							{DEVELOPER_ARTIFACTS.map((item) => {
								const expanded = expandedDevId === item.id;
								return (
									<div key={item.id}>
										<button
											type="button"
											onClick={() => setExpandedDevId(expanded ? '' : item.id)}
											aria-expanded={expanded}
											className="w-full flex items-center justify-between gap-3 px-4 py-3 text-left bg-transparent border-0 cursor-pointer hover:bg-[var(--bg-secondary)] transition-colors"
										>
											<span className="flex items-center gap-2.5 min-w-0">
												{expanded ? (
													<ChevronDown size={14} className="shrink-0 text-[var(--text-muted)]" />
												) : (
													<ChevronRight size={14} className="shrink-0 text-[var(--text-muted)]" />
												)}
												<code className="text-xs font-semibold text-[var(--text-primary)]">
													{item.name}
												</code>
												<span className="hidden sm:inline text-xs text-[var(--text-muted)] truncate">
													{item.ecosystem}
												</span>
											</span>
											<span className="font-mono text-xs text-[var(--text-secondary)] shrink-0">
												{formatGiB(item.sizeGiB)}
											</span>
										</button>
										{expanded && (
											<div className="px-4 pb-3.5 pt-1 text-xs leading-relaxed text-[var(--text-secondary)] bg-[var(--bg-surface)]/80 space-y-1">
												<p className="m-0">{item.contents}</p>
												<p className="m-0">
													<strong className="text-[var(--text-primary)]">Restore:</strong> {item.restore}
												</p>
												<p className="m-0 font-mono text-[11px] text-[var(--text-muted)]">
													Cleanup support: {item.supported ? `Supported with ${item.manifest}` : 'Inspection only'}
												</p>
											</div>
										)}
									</div>
								);
							})}
						</div>
					</article>
				</div>
			</div>
		</section>
	);
}
