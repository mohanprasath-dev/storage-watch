import { useState } from 'react';
import {
	Check,
	Copy,
	Download,
	FolderArchive,
	HardDrive,
	MousePointerClick,
} from 'lucide-react';
import { CURRENT_RELEASE, SHA256_VERIFY_COMMAND } from '@/data/release';
import { copyTextSafely } from '@/lib/format';

const INSTALL_STEPS = [
	{
		id: 'download',
		num: '01',
		title: 'Download',
		summary: `Grab ${CURRENT_RELEASE.zip.fileName} (${CURRENT_RELEASE.zip.sizeLabel}) from GitHub Releases.`,
		icon: Download,
	},
	{
		id: 'extract',
		num: '02',
		title: 'Extract',
		summary: 'Right-click the ZIP, choose Extract All, and keep the folder together in a writable location.',
		icon: FolderArchive,
	},
	{
		id: 'open',
		num: '03',
		title: 'Open',
		summary: 'Double-click StorageWatch.exe. No installer or administrator permissions are needed.',
		icon: MousePointerClick,
	},
	{
		id: 'drives',
		num: '04',
		title: 'Choose drives',
		summary: 'Pick a theme, select fixed drives, and run your first scan. Scheduling is enabled separately in Settings → Monitoring.',
		icon: HardDrive,
	},
] as const;

export function InstallationSection() {
	const [stepIndex, setStepIndex] = useState(0);
	const [copiedHash, setCopiedHash] = useState(false);
	const [copiedCmd, setCopiedCmd] = useState(false);
	const [copiedLink, setCopiedLink] = useState(false);
	const [copyError, setCopyError] = useState<string | null>(null);

	const active = INSTALL_STEPS[stepIndex];

	async function handleCopy(text: string, setter: (v: boolean) => void) {
		setCopyError(null);
		const ok = await copyTextSafely(text);
		if (ok) {
			setter(true);
			window.setTimeout(() => setter(false), 2000);
		} else {
			setCopyError('Clipboard unavailable in this browser context. Please select and copy the value manually.');
		}
	}

	return (
		<section id="install" className="sw-section border-t border-[var(--border-default)] bg-[var(--bg-surface)]/35">
			<div className="sw-container">
				<div className="max-w-2xl mb-12">
					<p className="m-0 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-muted)] mb-3">
						Installation
					</p>
					<h2
						className="m-0 font-medium leading-[1.06] tracking-[-0.03em] text-[var(--text-primary)]"
						style={{ fontSize: 'var(--sw-text-section)' }}
					>
						Up and running
						<br />
						in a few steps.
					</h2>
				</div>

				<div className="grid grid-cols-1 gap-8 lg:grid-cols-12">
					{/* Stepper list */}
					<div className="lg:col-span-5 space-y-3">
						<div className="space-y-3" role="tablist" aria-label="Installation steps">
							{INSTALL_STEPS.map((step, i) => {
								const Icon = step.icon;
								const isSelected = i === stepIndex;
								return (
									<button
										key={step.id}
										type="button"
										role="tab"
										aria-selected={isSelected}
										onClick={() => setStepIndex(i)}
										className={`w-full text-left rounded-[18px] p-5 border transition-colors cursor-pointer flex items-start gap-4 ${
											isSelected
												? 'bg-[var(--bg-surface)] border-[var(--border-strong)] shadow-[var(--shadow-subtle)]'
												: 'bg-transparent border-[var(--border-default)] hover:bg-[var(--bg-surface)]/60'
										}`}
									>
										<span
											className={`flex h-10 w-10 shrink-0 items-center justify-center rounded-[12px] font-mono text-xs font-semibold ${
												isSelected
													? 'sw-pastel-blue'
													: 'bg-[var(--bg-secondary)] text-[var(--text-secondary)]'
											}`}
										>
											<Icon size={17} aria-hidden="true" />
										</span>
										<div>
											<div className="flex items-center gap-2">
												<span className="font-mono text-[11px] text-[var(--text-muted)]">
													{step.num}
												</span>
												<span className="text-base font-medium text-[var(--text-primary)]">
													{step.title}
												</span>
											</div>
											<p className="m-0 mt-1 text-sm leading-relaxed text-[var(--text-secondary)]">
												{step.summary}
											</p>
										</div>
									</button>
								);
							})}
						</div>

						<div className="flex items-center justify-between pt-2">
							<button
								type="button"
								onClick={() => setStepIndex((i) => Math.max(0, i - 1))}
								disabled={stepIndex === 0}
								className="sw-btn-secondary disabled:opacity-40 disabled:cursor-not-allowed text-xs px-4 py-2 min-h-[40px]"
							>
								← Back
							</button>
							<span className="font-mono text-xs text-[var(--text-muted)]">
								Step {stepIndex + 1} of {INSTALL_STEPS.length}
							</span>
							<button
								type="button"
								onClick={() => setStepIndex((i) => Math.min(INSTALL_STEPS.length - 1, i + 1))}
								disabled={stepIndex === INSTALL_STEPS.length - 1}
								className="sw-btn-primary disabled:opacity-40 disabled:cursor-not-allowed text-xs px-4 py-2 min-h-[40px]"
							>
								Next →
							</button>
						</div>
					</div>

					{/* Synchronized Visual Panel */}
					<div className="lg:col-span-7 flex flex-col gap-5">
						<div className="rounded-[24px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 shadow-[var(--shadow-card)] flex-1 flex flex-col justify-between gap-6">
							<div className="space-y-4">
								<span className="inline-block rounded-full bg-[var(--bg-secondary)] px-3 py-1 font-mono text-[11px] text-[var(--text-muted)]">
									Step {active.num} · {active.title}
								</span>

								{stepIndex === 0 && (
									<div className="rounded-[16px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/55 p-5 space-y-4">
										<div className="flex flex-wrap items-center justify-between gap-3">
											<div className="flex items-center gap-3 min-w-0">
												<div className="h-12 w-12 shrink-0 rounded-[12px] sw-pastel-blue flex items-center justify-center">
													<FolderArchive size={22} aria-hidden="true" />
												</div>
												<div className="min-w-0">
													<div className="font-mono text-sm font-semibold text-[var(--text-primary)] truncate">
														{CURRENT_RELEASE.zip.fileName}
													</div>
													<div className="text-xs text-[var(--text-secondary)]">
														{CURRENT_RELEASE.zip.sizeLabel} · {CURRENT_RELEASE.platform} ({CURRENT_RELEASE.architecture})
													</div>
												</div>
											</div>
										</div>
										<div className="flex flex-wrap gap-2.5">
											<a href={CURRENT_RELEASE.zip.downloadUrl} className="sw-btn-primary text-sm">
												<Download size={16} aria-hidden="true" />
												Download ZIP
											</a>
											<button
												type="button"
												onClick={() => handleCopy(CURRENT_RELEASE.zip.downloadUrl, setCopiedLink)}
												className="sw-btn-secondary text-sm"
											>
												{copiedLink ? <Check size={15} /> : <Copy size={15} />}
												{copiedLink ? 'Link copied' : 'Copy link'}
											</button>
										</div>
									</div>
								)}

								{stepIndex === 1 && (
									<div className="rounded-[16px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/55 p-5 space-y-3">
										<div className="font-mono text-xs text-[var(--text-muted)]">
											Extracted package contents
										</div>
										<ul className="m-0 p-0 list-none space-y-2 font-mono text-xs">
											{CURRENT_RELEASE.packageContents.map((entry) => (
												<li
													key={entry}
													className="rounded-lg bg-[var(--bg-surface)] border border-[var(--border-default)] px-3 py-2 text-[var(--text-primary)]"
												>
													{entry}
												</li>
											))}
										</ul>
									</div>
								)}

								{stepIndex === 2 && (
									<div className="rounded-[16px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/55 p-5 space-y-3">
										<div className="rounded-[12px] bg-[var(--bg-surface)] border border-[var(--border-default)] p-4">
											<h3 className="m-0 text-sm font-semibold text-[var(--text-primary)]">
												Welcome to Storage Watch
											</h3>
											<p className="m-0 mt-1 text-xs leading-relaxed text-[var(--text-secondary)]">
												Choose <strong className="text-[var(--text-primary)]">Try with sample data</strong> for a safe walkthrough, or <strong className="text-[var(--text-primary)]">Get started</strong> to configure your theme, drives, and alerts.
											</p>
										</div>
										<p className="m-0 text-xs text-[var(--text-muted)]">
											Note: Reports default to <code>%LOCALAPPDATA%\StorageWatch\Reports</code>. Create an empty <code>StorageWatch.portable</code> file beside the EXE before first launch for folder-local storage.
										</p>
									</div>
								)}

								{stepIndex === 3 && (
									<div className="rounded-[16px] border border-[var(--border-default)] bg-[var(--bg-secondary)]/55 p-5 space-y-3">
										<div className="text-xs font-medium text-[var(--text-primary)]">
											Onboarding preferences
										</div>
										<div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5 text-xs font-mono">
											<div className="rounded-lg bg-[var(--bg-surface)] border border-[var(--border-default)] p-3 flex items-center justify-between">
												<span>C: Windows</span>
												<span className="sw-pastel-sage px-2 py-0.5 rounded text-[10px]">Selected</span>
											</div>
											<div className="rounded-lg bg-[var(--bg-surface)] border border-[var(--border-default)] p-3 flex items-center justify-between">
												<span>D: Projects</span>
												<span className="sw-pastel-sage px-2 py-0.5 rounded text-[10px]">Selected</span>
											</div>
										</div>
										<p className="m-0 text-xs text-[var(--text-secondary)]">
											Enable optional scheduled checks separately in <strong className="text-[var(--text-primary)]">Settings → Monitoring</strong>.
										</p>
									</div>
								)}
							</div>

							{/* Verify SHA-256 & Notice */}
							<div className="space-y-3 pt-4 border-t border-[var(--border-default)]">
								<div className="flex flex-wrap items-center justify-between gap-2 text-xs">
									<span className="font-medium text-[var(--text-primary)]">
										Verify SHA-256 checksum
									</span>
									<a
										href={CURRENT_RELEASE.releasePageUrl}
										target="_blank"
										rel="noopener noreferrer"
										className="text-[var(--text-secondary)] hover:text-[var(--text-primary)] underline underline-offset-2"
									>
										Release notes ↗
									</a>
								</div>

								<div className="flex items-center justify-between gap-2 rounded-lg border border-[var(--border-default)] bg-[var(--bg-secondary)] px-3 py-2">
									<code className="text-[11px] text-[var(--text-primary)] truncate">
										{CURRENT_RELEASE.zip.sha256}
									</code>
									<button
										type="button"
										onClick={() => handleCopy(CURRENT_RELEASE.zip.sha256, setCopiedHash)}
										className="shrink-0 inline-flex items-center gap-1 rounded px-2 py-1 text-[11px] font-medium bg-[var(--bg-surface)] border border-[var(--border-default)] text-[var(--text-primary)] cursor-pointer"
									>
										{copiedHash ? <Check size={12} /> : <Copy size={12} />}
										{copiedHash ? 'Copied' : 'Copy'}
									</button>
								</div>

								<div className="flex items-center justify-between gap-2 rounded-lg border border-[var(--border-default)] bg-[var(--bg-secondary)] px-3 py-2">
									<code className="text-[11px] text-[var(--text-secondary)] truncate">
										{SHA256_VERIFY_COMMAND}
									</code>
									<button
										type="button"
										onClick={() => handleCopy(SHA256_VERIFY_COMMAND, setCopiedCmd)}
										className="shrink-0 inline-flex items-center gap-1 rounded px-2 py-1 text-[11px] font-medium bg-[var(--bg-surface)] border border-[var(--border-default)] text-[var(--text-primary)] cursor-pointer"
									>
										{copiedCmd ? <Check size={12} /> : <Copy size={12} />}
										{copiedCmd ? 'Copied' : 'Copy'}
									</button>
								</div>

								<p className="m-0 text-[11px] leading-relaxed text-[var(--text-muted)]">
									<strong>Unsigned build notice:</strong> This open-source release is not code-signed, so Windows SmartScreen may show a warning on first launch. Verify the SHA-256 checksum above before running.
								</p>
								{copyError && (
									<p className="m-0 rounded-lg border border-[#DFC467] sw-pastel-yellow px-3 py-2 text-xs" role="alert">
										{copyError}
									</p>
								)}
							</div>
						</div>
					</div>
				</div>
			</div>
		</section>
	);
}
