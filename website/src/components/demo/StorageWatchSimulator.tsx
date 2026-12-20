import { useEffect, useMemo, useRef, useState } from 'react';
import {
	AlertTriangle,
	CheckCircle2,
	ChevronRight,
	Copy,
	Folder,
	HardDrive,
	History,
	LayoutGrid,
	Play,
	RotateCcw,
	ShieldCheck,
	Trash2,
	X,
} from 'lucide-react';
import {
	DUPLICATE_GROUPS,
	HISTORY_SERIES,
	RECENT_CHANGES,
	calculateDuplicateSavingsMiB,
	createInitialDrives,
	flattenEligibleCleanupFolders,
	reconcileTotals,
	type DriveInfo,
	type FolderNode,
} from '@/data/simulator-data';
import { formatGiB, formatMiB, formatPercent } from '@/lib/format';
import { LOGO_QUADRANTS, LOGO_VIEWBOX } from '@/components/brand/logo-geometry';
import { SectionErrorBoundary, SkeletonDashboard } from '@/components/loading/Feedback';

type SimulatorTab = 'overview' | 'explore' | 'changes' | 'duplicates' | 'cleanup';

const TABS: { id: SimulatorTab; label: string; icon: typeof LayoutGrid }[] = [
	{ id: 'overview', label: 'Overview', icon: LayoutGrid },
	{ id: 'explore', label: 'Explore storage', icon: Folder },
	{ id: 'changes', label: 'Recent changes', icon: History },
	{ id: 'duplicates', label: 'Find duplicates', icon: Copy },
	{ id: 'cleanup', label: 'Review cleanup', icon: ShieldCheck },
];

export function StorageWatchSimulator() {
	return (
		<SectionErrorBoundary
			fallbackTitle="Interactive simulator couldn't load"
			fallbackMessage="The browser-only Storage Watch simulator encountered an error. No personal files were accessed."
		>
			<StorageWatchSimulatorInner />
		</SectionErrorBoundary>
	);
}

function StorageWatchSimulatorInner() {
	const [drives, setDrives] = useState<DriveInfo[]>(() => createInitialDrives());
	const [activeTab, setActiveTab] = useState<SimulatorTab>('overview');
	const [selectedDriveId, setSelectedDriveId] = useState<'C' | 'D'>('D');
	const [breadcrumbIds, setBreadcrumbIds] = useState<string[]>([]);

	// Hydration readiness marker so interactive controls never silently drop early clicks
	const [isHydrated, setIsHydrated] = useState(false);
	useEffect(() => {
		setIsHydrated(true);
	}, []);

	// Scan simulation state
	const [isScanning, setIsScanning] = useState(false);
	const [scanProgress, setScanProgress] = useState(0);
	const [scanNotice, setScanNotice] = useState<string | null>(null);
	const scanTimerRef = useRef<number | null>(null);

	// Cleanup simulation state
	const [recycledIds, setRecycledIds] = useState<string[]>([]);
	const [confirmTarget, setConfirmTarget] = useState<FolderNode | null>(null);
	const [cleanupMessage, setCleanupMessage] = useState<string | null>(null);
	const cancelBtnRef = useRef<HTMLButtonElement | null>(null);
	const dialogRef = useRef<HTMLDivElement | null>(null);
	const lastTriggerRef = useRef<HTMLElement | null>(null);

	const totals = useMemo(() => reconcileTotals(drives), [drives]);
	const activeDrive = useMemo(
		() => drives.find((d) => d.id === selectedDriveId) ?? drives[0],
		[drives, selectedDriveId],
	);

	// Resolve current folder path inside Explore tab
	const { currentFolder, breadcrumbs } = useMemo(() => {
		const trail: FolderNode[] = [activeDrive.root];
		let node = activeDrive.root;
		for (const id of breadcrumbIds) {
			const next = node.children?.find((child) => child.id === id);
			if (!next) break;
			trail.push(next);
			node = next;
		}
		return { currentFolder: node, breadcrumbs: trail };
	}, [activeDrive, breadcrumbIds]);

	const eligibleFolders = useMemo(() => flattenEligibleCleanupFolders(drives), [drives]);
	const recycledFolders = useMemo(
		() => eligibleFolders.filter((f) => recycledIds.includes(f.id)),
		[eligibleFolders, recycledIds],
	);
	const recycledTotalGiB = useMemo(
		() => Number(recycledFolders.reduce((sum, f) => sum + f.sizeGiB, 0).toFixed(1)),
		[recycledFolders],
	);

	const duplicateSavingsMiB = useMemo(
		() => calculateDuplicateSavingsMiB(DUPLICATE_GROUPS),
		[],
	);

	useEffect(() => {
		if (confirmTarget) {
			cancelBtnRef.current?.focus();
		} else if (lastTriggerRef.current) {
			lastTriggerRef.current.focus();
			lastTriggerRef.current = null;
		}
	}, [confirmTarget]);

	useEffect(() => {
		if (!confirmTarget) return;
		const onKeyDown = (e: KeyboardEvent) => {
			if (e.key === 'Escape') {
				e.preventDefault();
				setConfirmTarget(null);
				return;
			}
			if (e.key === 'Tab' && dialogRef.current) {
				const focusable = Array.from(
					dialogRef.current.querySelectorAll<HTMLElement>(
						'button:not([disabled]), [href], input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])',
					),
				);
				if (focusable.length === 0) return;
				const first = focusable[0];
				const last = focusable[focusable.length - 1];
				if (e.shiftKey && document.activeElement === first) {
					e.preventDefault();
					last.focus();
				} else if (!e.shiftKey && document.activeElement === last) {
					e.preventDefault();
					first.focus();
				}
			}
		};
		window.addEventListener('keydown', onKeyDown);
		return () => window.removeEventListener('keydown', onKeyDown);
	}, [confirmTarget]);

	useEffect(() => {
		return () => {
			if (scanTimerRef.current) window.clearInterval(scanTimerRef.current);
		};
	}, []);

	function startScan() {
		if (isScanning) return;
		setIsScanning(true);
		setScanProgress(8);
		setScanNotice('Scanning synthetic drive metadata...');

		scanTimerRef.current = window.setInterval(() => {
			setScanProgress((prev) => {
				if (prev >= 100) {
					if (scanTimerRef.current) window.clearInterval(scanTimerRef.current);
					scanTimerRef.current = null;
					setIsScanning(false);
					setScanNotice('Sample scan complete. 2 drives reconciled (no personal files accessed).');
					return 100;
				}
				return Math.min(100, prev + 18);
			});
		}, 180);
	}

	function cancelScan() {
		if (scanTimerRef.current) {
			window.clearInterval(scanTimerRef.current);
			scanTimerRef.current = null;
		}
		setIsScanning(false);
		setScanProgress(0);
		setScanNotice('Sample scan cancelled.');
	}

	function handleSimulateCleanup() {
		if (!confirmTarget) return;
		const target = confirmTarget;
		setRecycledIds((prev) => (prev.includes(target.id) ? prev : [...prev, target.id]));
		setConfirmTarget(null);
		setCleanupMessage(
			`Simulation complete. No files were moved or deleted. ${target.name} (${formatGiB(target.sizeGiB)}) is now listed in the simulated Recycle Bin — disk available space stays ${formatGiB(totals.availableGiB)} until emptied.`,
		);
	}

	function resetDemo() {
		cancelScan();
		setDrives(createInitialDrives());
		setActiveTab('overview');
		setSelectedDriveId('D');
		setBreadcrumbIds([]);
		setRecycledIds([]);
		setConfirmTarget(null);
		setCleanupMessage(null);
		setScanNotice(null);
	}

	const history = HISTORY_SERIES['7d'];
	const minUsed = 568;
	const maxUsed = 594;
	const linePath = history
		.map((pt, i) => {
			const x = 16 + (i / (history.length - 1)) * 328;
			const y = 96 - ((pt.usedGiB - minUsed) / (maxUsed - minUsed)) * 72;
			return `${i === 0 ? 'M' : 'L'} ${x.toFixed(1)} ${y.toFixed(1)}`;
		})
		.join(' ');

	return (
		<section id="demo" className="sw-section" data-hydrated={isHydrated ? 'true' : 'false'}>
			<div className="sw-container">
				<div className="mx-auto max-w-2xl text-center mb-10 md:mb-12">
					<p className="m-0 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-muted)] mb-3">
						Interactive simulator
					</p>
					<h2
						className="m-0 font-medium leading-[1.06] tracking-[-0.03em] text-[var(--text-primary)]"
						style={{ fontSize: 'var(--sw-text-section)' }}
					>
						Take Storage Watch for a spin.
					</h2>
					<p className="m-0 mt-4 text-[var(--sw-text-body)] leading-relaxed text-[var(--text-secondary)]">
						Explore a sample computer, investigate storage usage, and see how cleanup works. No download required.
					</p>
				</div>

				{/* Simulator Window Frame */}
				<div
					inert={!isHydrated}
					aria-busy={!isHydrated}
					className="rounded-[24px] border border-[var(--border-default)] bg-[var(--bg-surface)] shadow-[var(--shadow-window)] overflow-hidden"
				>
					{/* Top Window Chrome */}
					<div className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--border-default)] bg-[var(--bg-secondary)] px-4 py-3">
						<div className="flex items-center gap-2.5 min-w-0">
							<svg viewBox={LOGO_VIEWBOX} width="18" height="18" aria-hidden="true">
								<path d={LOGO_QUADRANTS.TL.d} fill="currentColor" />
								<path d={LOGO_QUADRANTS.TR.d} fill="currentColor" />
								<path d={LOGO_QUADRANTS.BL.d} fill="currentColor" />
								<path d={LOGO_QUADRANTS.BR.d} fill="currentColor" />
							</svg>
							<span className="text-sm font-semibold text-[var(--text-primary)]">
								Storage Watch
							</span>
							<span className="rounded-full bg-[#FFF1BC] text-[#47390C] px-2.5 py-0.5 font-mono text-[10px] font-medium">
								Sample data · Local browser simulation
							</span>
						</div>

						<div className="flex flex-wrap items-center gap-2">
							{!isScanning ? (
								<button
									type="button"
									disabled={!isHydrated}
									onClick={startScan}
									className="inline-flex items-center gap-1.5 rounded-lg bg-[var(--btn-primary-bg)] text-[var(--btn-primary-fg)] px-3 py-1.5 text-xs font-medium border-0 cursor-pointer"
								>
									<Play size={12} aria-hidden="true" />
									Scan now
								</button>
							) : (
								<button
									type="button"
									onClick={cancelScan}
									className="inline-flex items-center gap-1.5 rounded-lg border border-[var(--border-strong)] bg-[var(--bg-surface)] text-[var(--text-primary)] px-3 py-1.5 text-xs font-medium cursor-pointer"
								>
									<X size={12} aria-hidden="true" />
									Cancel scan ({scanProgress}%)
								</button>
							)}
							<button
								type="button"
								onClick={resetDemo}
								className="inline-flex items-center gap-1.5 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] text-[var(--text-secondary)] hover:text-[var(--text-primary)] px-3 py-1.5 text-xs font-medium cursor-pointer"
							>
								<RotateCcw size={12} aria-hidden="true" />
								Reset demo
							</button>
						</div>
					</div>

					{/* Progress / Status Strip */}
					{(isScanning || scanNotice) && (
						<div
							className="border-b border-[var(--border-default)] bg-[var(--bg-secondary)]/55 px-4 py-2 text-xs flex flex-wrap items-center justify-between gap-2"
							role="status"
							aria-live="polite"
						>
							<span className="inline-flex items-center gap-2 text-[var(--text-secondary)]">
								{isScanning && (
									<svg
										data-brand-loader
										viewBox={LOGO_VIEWBOX}
										width="16"
										height="16"
										aria-hidden="true"
										className="overflow-visible"
										style={{ animation: 'sw-spin 1.8s linear infinite' }}
									>
										<path d={LOGO_QUADRANTS.TL.d} fill="#D6E5F5" />
										<path d={LOGO_QUADRANTS.TR.d} fill="#DFECD6" />
										<path d={LOGO_QUADRANTS.BL.d} fill="#FFF1BC" />
										<path d={LOGO_QUADRANTS.BR.d} fill="#E9DDF5" />
									</svg>
								)}
								{scanNotice}
							</span>
							{isScanning && (
								<div className="w-40 h-1.5 rounded-full bg-[var(--bg-muted)] overflow-hidden">
									<div
										className="h-full rounded-full bg-[#3A5A7E] dark:bg-[#D6E5F5] transition-all duration-150"
										style={{ width: `${scanProgress}%` }}
									/>
								</div>
							)}
						</div>
					)}

					{/* Mobile Tabs */}
					<div
						className="flex md:hidden overflow-x-auto border-b border-[var(--border-default)] bg-[var(--bg-secondary)]/40 px-2 py-2 gap-1"
						role="tablist"
						aria-label="Simulator sections"
					>
						{TABS.map((tab) => {
							const Icon = tab.icon;
							const active = activeTab === tab.id;
							return (
								<button
									key={tab.id}
									type="button"
									role="tab"
									aria-selected={active}
									onClick={() => setActiveTab(tab.id)}
									className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg px-3 py-2 text-xs font-medium border cursor-pointer shrink-0 ${
										active
											? 'bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-default)]'
											: 'bg-transparent text-[var(--text-secondary)] border-transparent'
									}`}
								>
									<Icon size={13} aria-hidden="true" />
									{tab.label}
								</button>
							);
						})}
					</div>

					{/* Main Shell */}
					<div className="grid grid-cols-1 md:grid-cols-[224px_1fr] min-h-[520px]">
						{/* Desktop Sidebar */}
						<aside
							className="hidden md:flex flex-col border-r border-[var(--border-default)] bg-[var(--bg-secondary)]/40 p-3.5"
							aria-label="Simulator sidebar"
						>
							<div className="space-y-1" role="tablist" aria-orientation="vertical">
								{TABS.map((tab) => {
									const Icon = tab.icon;
									const active = activeTab === tab.id;
									return (
										<button
											key={tab.id}
											type="button"
											role="tab"
											aria-selected={active}
											onClick={() => setActiveTab(tab.id)}
											className={`w-full flex items-center gap-2.5 rounded-[10px] px-3 py-2.5 text-left text-[13px] font-medium border cursor-pointer transition-colors ${
												active
													? 'bg-[var(--bg-surface)] text-[var(--text-primary)] border-[var(--border-default)] shadow-[var(--shadow-subtle)]'
													: 'bg-transparent text-[var(--text-secondary)] border-transparent hover:bg-[var(--bg-surface)]/60 hover:text-[var(--text-primary)]'
											}`}
										>
											<Icon size={15} aria-hidden="true" />
											{tab.label}
										</button>
									);
								})}
							</div>

							<div className="mt-6 pt-5 border-t border-[var(--border-default)] space-y-2.5">
								<p className="m-0 px-2 font-mono text-[10px] uppercase tracking-[0.08em] text-[var(--text-muted)]">
									Select Drive
								</p>
								{drives.map((d) => {
									const selected = selectedDriveId === d.id;
									const pct = formatPercent(d.usedGiB, d.capacityGiB);
									return (
										<button
											key={d.id}
											type="button"
											onClick={() => {
												setSelectedDriveId(d.id);
												setBreadcrumbIds([]);
											}}
											aria-pressed={selected}
											className={`w-full text-left rounded-[10px] p-2.5 border cursor-pointer transition-colors ${
												selected
													? 'bg-[var(--bg-surface)] border-[var(--border-strong)]'
													: 'bg-transparent border-transparent hover:bg-[var(--bg-surface)]/60'
											}`}
										>
											<div className="flex items-center justify-between text-xs font-medium text-[var(--text-primary)]">
												<span className="inline-flex items-center gap-1.5">
													<HardDrive size={13} aria-hidden="true" />
													{d.id}:
												</span>
												<span className="font-mono text-[11px] text-[var(--text-muted)]">
													{d.availableGiB} GiB free
												</span>
											</div>
											<div className="mt-2 h-1.5 rounded-full bg-[var(--bg-muted)] overflow-hidden">
												<div
													className="h-full rounded-full"
													style={{
														width: `${pct}%`,
														backgroundColor: d.id === 'C' ? '#4C739C' : '#436E4B',
													}}
												/>
											</div>
										</button>
									);
								})}
							</div>

							{recycledIds.length > 0 && (
								<div className="mt-auto pt-4">
									<div className="rounded-[12px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-3 text-xs space-y-1">
										<div className="flex items-center gap-1.5 font-medium text-[var(--text-primary)]">
											<Trash2 size={13} aria-hidden="true" />
											Simulated Recycle Bin
										</div>
										<div className="font-mono text-[11px] text-[var(--text-muted)]">
											{recycledIds.length} item(s) · {formatGiB(recycledTotalGiB)}
										</div>
										<div className="text-[11px] text-[var(--text-secondary)]">
											Available space unchanged until emptied.
										</div>
									</div>
								</div>
							)}
						</aside>

						{/* Tab Content */}
						<div className="p-5 md:p-6 space-y-5" role="tabpanel">
							{/* Cleanup status alert */}
							{cleanupMessage && (
								<div
									className="rounded-[12px] border border-[#DFC467] sw-pastel-yellow px-4 py-3 text-xs leading-relaxed flex items-start justify-between gap-3"
									role="status"
									aria-live="polite"
								>
									<div className="flex items-start gap-2">
										<CheckCircle2 size={15} className="shrink-0 mt-0.5" aria-hidden="true" />
										<span>{cleanupMessage}</span>
									</div>
									<button
										type="button"
										onClick={() => setCleanupMessage(null)}
										aria-label="Dismiss simulation message"
										className="bg-transparent border-0 p-0.5 cursor-pointer text-[#47390C]"
									>
										<X size={14} aria-hidden="true" />
									</button>
								</div>
							)}

							{activeTab === 'overview' && isScanning && scanProgress < 28 && (
								<SkeletonDashboard />
							)}

							{activeTab === 'overview' && !(isScanning && scanProgress < 28) && (
								<div className="space-y-5">
									<div className="flex flex-wrap items-center justify-between gap-2">
										<div>
											<h3 className="m-0 text-lg font-semibold text-[var(--text-primary)]">
												Overview
											</h3>
											<p className="m-0 text-xs text-[var(--text-muted)] mt-0.5">
												All monitored drives (C: and D:) · Synthetic desktop snapshot
											</p>
										</div>
										<button
											type="button"
											onClick={() => setActiveTab('cleanup')}
											className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-secondary)] px-3 py-1.5 text-xs font-medium text-[var(--text-primary)] cursor-pointer hover:border-[var(--border-strong)]"
										>
											Review {eligibleFolders.length - recycledIds.length} cleanup candidates →
										</button>
									</div>

									<div className="grid grid-cols-2 lg:grid-cols-4 gap-3">
										<div className="sw-pastel-blue rounded-[14px] p-4">
											<div className="font-mono text-[10px] uppercase tracking-[0.06em] opacity-75">
												Total capacity
											</div>
											<div className="mt-1.5 font-mono text-2xl font-semibold tracking-[-0.02em]">
												{formatGiB(totals.capacityGiB)}
											</div>
										</div>
										<div className="sw-pastel-sage rounded-[14px] p-4">
											<div className="font-mono text-[10px] uppercase tracking-[0.06em] opacity-75">
												Available
											</div>
											<div className="mt-1.5 font-mono text-2xl font-semibold tracking-[-0.02em]">
												{formatGiB(totals.availableGiB)}
											</div>
										</div>
										<div className="sw-pastel-yellow rounded-[14px] p-4">
											<div className="font-mono text-[10px] uppercase tracking-[0.06em] opacity-75">
												Used
											</div>
											<div className="mt-1.5 font-mono text-2xl font-semibold tracking-[-0.02em]">
												{formatGiB(totals.usedGiB)}
											</div>
										</div>
										<div className="sw-pastel-lavender rounded-[14px] p-4">
											<div className="font-mono text-[10px] uppercase tracking-[0.06em] opacity-75">
												Weekly growth
											</div>
											<div className="mt-1.5 font-mono text-2xl font-semibold tracking-[-0.02em]">
												+{formatGiB(totals.weeklyGrowthGiB)}
											</div>
										</div>
									</div>

									<div className="grid grid-cols-1 lg:grid-cols-12 gap-4">
										<div className="lg:col-span-7 rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/35 p-4">
											<div className="flex items-center justify-between mb-3">
												<span className="text-xs font-medium text-[var(--text-primary)]">
													Combined used space (7 days)
												</span>
												<span className="font-mono text-[11px] text-[var(--text-muted)]">
													573.4 → 588.0 GiB
												</span>
											</div>
											<svg
												viewBox="0 0 360 112"
												className="w-full h-auto"
												role="img"
												aria-label="7-day combined used space chart from 573.4 GiB to 588.0 GiB"
											>
												<line x1="16" y1="24" x2="344" y2="24" stroke="var(--border-default)" strokeDasharray="3 3" />
												<line x1="16" y1="60" x2="344" y2="60" stroke="var(--border-default)" strokeDasharray="3 3" />
												<line x1="16" y1="96" x2="344" y2="96" stroke="var(--border-default)" />
												<path
													d={linePath}
													fill="none"
													stroke="currentColor"
													className="text-[#553C78] dark:text-[#E9DDF5]"
													strokeWidth="2.4"
													strokeLinecap="round"
													strokeLinejoin="round"
												/>
											</svg>
										</div>

										<div className="lg:col-span-5 rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/35 p-4 space-y-3">
											<span className="text-xs font-medium text-[var(--text-primary)] block">
												Drives
											</span>
											{drives.map((d) => {
												const pct = formatPercent(d.usedGiB, d.capacityGiB);
												return (
													<div key={d.id} className="space-y-1.5">
														<div className="flex justify-between text-xs font-mono">
															<span className="font-semibold text-[var(--text-primary)]">
																{d.label}
															</span>
															<span className="text-[var(--text-muted)]">
																{d.usedGiB} / {d.capacityGiB} GiB ({pct}%)
															</span>
														</div>
														<div className="h-2 rounded-full bg-[var(--bg-muted)] overflow-hidden">
															<div
																className="h-full rounded-full"
																style={{
																	width: `${pct}%`,
																	backgroundColor: d.id === 'C' ? '#4C739C' : '#436E4B',
																}}
															/>
														</div>
													</div>
												);
											})}
											{recycledIds.length > 0 && (
												<div className="pt-2 border-t border-[var(--border-default)] text-[11px] font-mono text-[var(--text-secondary)]">
													Simulated Recycle Bin: {formatGiB(recycledTotalGiB)} (separate from free space)
												</div>
											)}
										</div>
									</div>
								</div>
							)}

							{activeTab === 'explore' && (
								<div className="space-y-4">
									<div className="flex flex-wrap items-center justify-between gap-3">
										<div>
											<h3 className="m-0 text-lg font-semibold text-[var(--text-primary)]">
												Explore storage
											</h3>
											<nav className="flex flex-wrap items-center gap-1 mt-1 font-mono text-xs" aria-label="Folder breadcrumbs">
												{breadcrumbs.map((crumb, idx) => (
													<span key={crumb.id} className="inline-flex items-center gap-1">
														{idx > 0 && <ChevronRight size={12} className="text-[var(--text-muted)]" />}
														<button
															type="button"
															onClick={() => setBreadcrumbIds(breadcrumbIds.slice(0, idx))}
															className={`bg-transparent border-0 p-0 font-mono text-xs cursor-pointer ${
																idx === breadcrumbs.length - 1
																	? 'text-[var(--text-primary)] font-semibold'
																	: 'text-[var(--text-secondary)] hover:underline'
															}`}
														>
															{crumb.name}
														</button>
													</span>
												))}
											</nav>
										</div>

										<div className="flex gap-1.5">
											{drives.map((d) => (
												<button
													key={d.id}
													type="button"
													onClick={() => {
														setSelectedDriveId(d.id);
														setBreadcrumbIds([]);
													}}
													className={`rounded-lg px-2.5 py-1 font-mono text-xs border cursor-pointer ${
														selectedDriveId === d.id
															? 'bg-[var(--btn-primary-bg)] text-[var(--btn-primary-fg)] border-transparent'
															: 'bg-[var(--bg-secondary)] text-[var(--text-secondary)] border-[var(--border-default)]'
													}`}
												>
													{d.id}:
												</button>
											))}
										</div>
									</div>

									<div className="divide-y divide-[var(--border-default)] rounded-[14px] border border-[var(--border-default)] overflow-hidden">
										{(currentFolder.children ?? []).map((child) => {
											const share = formatPercent(child.sizeGiB, currentFolder.sizeGiB);
											const isRecycled = recycledIds.includes(child.id);
											const hasChildren = Boolean(child.children?.length);
											return (
												<div
													key={child.id}
													className="flex flex-wrap items-center justify-between gap-3 px-4 py-3 bg-[var(--bg-surface)] hover:bg-[var(--bg-secondary)]/55 transition-colors"
												>
													<div className="flex items-center gap-2.5 min-w-0 flex-1">
														<Folder size={15} className="shrink-0 text-[var(--text-muted)]" aria-hidden="true" />
														<div className="min-w-0">
															{hasChildren ? (
																<button
																	type="button"
																	onClick={() => setBreadcrumbIds([...breadcrumbIds, child.id])}
																	className="bg-transparent border-0 p-0 text-sm font-medium text-[var(--text-primary)] hover:underline cursor-pointer text-left"
																>
																	{child.name}
																</button>
															) : (
																<span className="text-sm font-medium text-[var(--text-primary)]">
																	{child.name}
																</span>
															)}
															<div className="text-[11px] font-mono text-[var(--text-muted)] truncate">
																{child.fileCount.toLocaleString('en-US')} files
																{isRecycled ? ' · In simulated Recycle Bin' : ''}
															</div>
														</div>
													</div>

													<div className="flex items-center gap-4 shrink-0">
														<div className="hidden sm:block w-24 h-1.5 rounded-full bg-[var(--bg-muted)] overflow-hidden">
															<div
																className="h-full rounded-full bg-[#4C739C] dark:bg-[#D6E5F5]"
																style={{ width: `${Math.min(100, share)}%` }}
															/>
														</div>
														<span className="font-mono text-xs font-medium text-[var(--text-primary)] w-16 text-right">
															{formatGiB(child.sizeGiB)}
														</span>
														{hasChildren && (
															<button
																type="button"
																onClick={() => setBreadcrumbIds([...breadcrumbIds, child.id])}
																aria-label={`Open ${child.name}`}
																className="bg-transparent border-0 p-1 cursor-pointer text-[var(--text-muted)] hover:text-[var(--text-primary)]"
															>
																<ChevronRight size={15} />
															</button>
														)}
													</div>
												</div>
											);
										})}
										{!currentFolder.children?.length && (
											<div className="p-6 text-center text-sm text-[var(--text-secondary)]">
												No nested sample subfolders below <code className="text-xs">{currentFolder.path}</code>.
											</div>
										)}
									</div>
								</div>
							)}

							{activeTab === 'changes' && (
								<div className="space-y-4">
									<div>
										<h3 className="m-0 text-lg font-semibold text-[var(--text-primary)]">
											Recent changes
										</h3>
										<p className="m-0 text-xs text-[var(--text-muted)] mt-0.5">
											Diff between previous sample snapshot and latest snapshot
										</p>
									</div>

									<div className="divide-y divide-[var(--border-default)] rounded-[14px] border border-[var(--border-default)] overflow-hidden">
										{RECENT_CHANGES.map((item) => (
											<div
												key={item.id}
												className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 text-xs"
											>
												<div className="min-w-0 flex-1">
													<div className="font-mono font-medium text-[var(--text-primary)] truncate">
														{item.path}
													</div>
													<div className="text-[var(--text-muted)] mt-0.5">
														{formatGiB(item.previousGiB)} → {formatGiB(item.currentGiB)}
													</div>
												</div>
												<div className="flex items-center gap-2 shrink-0">
													<span
														className={`rounded-md px-2 py-0.5 font-mono text-[10px] font-medium ${
															item.status === 'Grown'
																? 'sw-pastel-yellow'
																: item.status === 'New'
																	? 'sw-pastel-lavender'
																	: 'sw-pastel-sage'
														}`}
													>
														{item.status}
													</span>
													<span className="font-mono font-semibold text-[var(--text-primary)] w-16 text-right">
														{item.deltaGiB > 0 ? `+${item.deltaGiB}` : item.deltaGiB} GiB
													</span>
												</div>
											</div>
										))}
									</div>
								</div>
							)}

							{activeTab === 'duplicates' && (
								<div className="space-y-4">
									<div className="flex flex-wrap items-center justify-between gap-2">
										<div>
											<h3 className="m-0 text-lg font-semibold text-[var(--text-primary)]">
												Find duplicates (opt-in review)
											</h3>
											<p className="m-0 text-xs text-[var(--text-muted)] mt-0.5">
												Matched by SHA-256 content hash. Potential redundant copies:{' '}
												<strong className="text-[var(--text-primary)]">
													{formatMiB(duplicateSavingsMiB)}
												</strong>
											</p>
										</div>
									</div>

									<div className="space-y-3">
										{DUPLICATE_GROUPS.map((group) => (
											<div
												key={group.id}
												className="rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/35 p-4 space-y-2"
											>
												<div className="flex flex-wrap items-center justify-between gap-2 text-xs font-mono">
													<span className="text-[var(--text-primary)] font-medium">
														SHA-256: {group.hashPrefix}
													</span>
													<span className="text-[var(--text-muted)]">
														{group.copies.length} copies · {formatMiB(group.sizeMiB)} each
													</span>
												</div>
												{group.copies.map((copy) => (
													<div
														key={copy.id}
														className="flex flex-wrap items-center justify-between gap-2 rounded-lg bg-[var(--bg-surface)] border border-[var(--border-default)] px-3 py-2 text-xs"
													>
														<span className="font-mono text-[var(--text-primary)] truncate">
															{copy.path}
														</span>
														<span className="font-mono text-[10px] text-[var(--text-muted)] shrink-0">
															{copy.recommendedKeep ? 'Suggested keep' : copy.modified}
														</span>
													</div>
												))}
											</div>
										))}
									</div>
								</div>
							)}

							{activeTab === 'cleanup' && (
								<div className="space-y-4">
									<div>
										<h3 className="m-0 text-lg font-semibold text-[var(--text-primary)]">
											Review cleanup candidates
										</h3>
										<p className="m-0 text-xs text-[var(--text-muted)] mt-0.5">
											Eligible allowlisted synthetic project folders. Simulated Recycle Bin actions never modify real files.
										</p>
									</div>

									<div className="space-y-3">
										{eligibleFolders.map((folder) => {
											const isRecycled = recycledIds.includes(folder.id);
											return (
												<div
													key={folder.id}
													className="rounded-[14px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/35 p-4 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3"
												>
													<div className="space-y-1 min-w-0">
														<div className="flex flex-wrap items-center gap-2">
															<code className="text-xs font-semibold text-[var(--text-primary)] break-all">
																{folder.path}
															</code>
															<span className="rounded bg-[var(--bg-muted)] px-1.5 py-0.5 font-mono text-[10px] text-[var(--text-secondary)]">
																{folder.regenerable?.manifest}
															</span>
														</div>
														<p className="m-0 text-xs text-[var(--text-secondary)]">
															{folder.regenerable?.kind} · {folder.regenerable?.restoreHint}
														</p>
													</div>

													<div className="flex items-center gap-3 shrink-0">
														<span className="font-mono text-sm font-semibold text-[var(--text-primary)]">
															{formatGiB(folder.sizeGiB)}
														</span>
														{isRecycled ? (
															<span className="rounded-lg sw-pastel-sage px-3 py-1.5 text-xs font-medium">
																In simulated Bin
															</span>
														) : (
															<button
																type="button"
																onClick={(e) => {
																	lastTriggerRef.current = e.currentTarget;
																	setConfirmTarget(folder);
																}}
																className="rounded-lg border border-[var(--border-strong)] bg-[var(--bg-surface)] hover:bg-[var(--bg-secondary)] text-[var(--text-primary)] px-3 py-1.5 text-xs font-medium cursor-pointer"
															>
																Review…
															</button>
														)}
													</div>
												</div>
											);
										})}
									</div>
								</div>
							)}
						</div>
					</div>
				</div>

				{/* Accessible Confirmation Dialog (Default: Cancel) */}
				{confirmTarget && (
					<div
						className="fixed inset-0 z-[70] flex items-center justify-center p-4 bg-[var(--overlay-bg)]"
						role="dialog"
						aria-modal="true"
						aria-labelledby="sim-cleanup-title"
					>
						<div
							ref={dialogRef}
							className="w-full max-w-md rounded-[20px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 shadow-[var(--shadow-window)] space-y-4"
						>
							<div className="flex items-start gap-3">
								<div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full sw-pastel-yellow">
									<AlertTriangle size={18} aria-hidden="true" />
								</div>
								<div>
									<h3
										id="sim-cleanup-title"
										className="m-0 text-base font-semibold text-[var(--text-primary)]"
									>
										Simulate sending folder to Recycle Bin?
									</h3>
									<p className="m-0 mt-1 text-xs text-[var(--text-secondary)]">
										This is a safe browser simulation. No files on your computer will be moved or deleted.
									</p>
								</div>
							</div>

							<div className="rounded-[12px] border border-[var(--border-default)] bg-[var(--bg-secondary)] p-3 space-y-1 text-xs">
								<div className="font-mono font-semibold text-[var(--text-primary)] break-all">
									{confirmTarget.path}
								</div>
								<div className="font-mono text-[var(--text-muted)]">
									Measured size: {formatGiB(confirmTarget.sizeGiB)} · {confirmTarget.regenerable?.manifest}
								</div>
								<div className="text-[var(--text-secondary)] pt-1">
									{confirmTarget.regenerable?.restoreHint}
								</div>
							</div>

							<div className="flex flex-col-reverse sm:flex-row sm:justify-end gap-2.5 pt-2">
								<button
									ref={cancelBtnRef}
									type="button"
									onClick={() => setConfirmTarget(null)}
									className="sw-btn-primary sm:order-2"
								>
									Cancel
								</button>
								<button
									type="button"
									onClick={handleSimulateCleanup}
									className="sw-btn-secondary sm:order-1"
								>
									Simulate cleanup
								</button>
							</div>
						</div>
					</div>
				)}
			</div>
		</section>
	);
}
