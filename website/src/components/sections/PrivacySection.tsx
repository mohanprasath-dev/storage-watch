import { useEffect, useRef, useState } from 'react';
import { AlertTriangle, ShieldCheck, X } from 'lucide-react';
import { SITE_CONFIG } from '@/config/site';
import { LOGO_QUADRANTS, LOGO_VIEWBOX } from '@/components/brand/logo-geometry';

const PRINCIPLES = [
	{
		num: '01',
		title: 'Local by design',
		body: 'Scans, comparisons, and reports remain on your PC in %LOCALAPPDATA%\\StorageWatch\\Reports.',
	},
	{
		num: '02',
		title: 'No telemetry',
		body: 'No accounts, analytics, crash-reporting endpoints, or background web servers inside the app.',
	},
	{
		num: '03',
		title: 'Confirmation required',
		body: 'Every Recycle Bin action requires explicit approval with Cancel as the default button.',
	},
	{
		num: '04',
		title: 'Open source',
		body: 'Review the complete C# and WPF source code under the MIT License on GitHub.',
	},
] as const;

export function PrivacySection() {
	const [dialogOpen, setDialogOpen] = useState(false);
	const triggerRef = useRef<HTMLButtonElement | null>(null);
	const dialogRef = useRef<HTMLDivElement | null>(null);
	const cancelRef = useRef<HTMLButtonElement | null>(null);
	const wasOpenRef = useRef(false);

	useEffect(() => {
		if (dialogOpen) {
			wasOpenRef.current = true;
			cancelRef.current?.focus();
		} else if (wasOpenRef.current) {
			wasOpenRef.current = false;
			triggerRef.current?.focus();
		}
	}, [dialogOpen]);

	useEffect(() => {
		if (!dialogOpen) return;
		const onKeyDown = (e: KeyboardEvent) => {
			if (e.key === 'Escape') {
				e.preventDefault();
				setDialogOpen(false);
				return;
			}
			if (e.key === 'Tab' && dialogRef.current) {
				const focusable = Array.from(
					dialogRef.current.querySelectorAll<HTMLElement>('button:not([disabled]), [href]'),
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
	}, [dialogOpen]);

	return (
		<section className="sw-section">
			<div className="sw-container">
				<div className="relative overflow-hidden rounded-[32px] bg-[var(--bg-inverse)] text-[var(--text-inverse)] p-8 md:p-14 border border-[var(--border-inverse)]">
					{/* Oversized watermark logo */}
					<svg
						viewBox={LOGO_VIEWBOX}
						className="pointer-events-none select-none absolute -right-24 -bottom-24 w-[420px] h-[420px] opacity-[0.045]"
						aria-hidden="true"
					>
						<path d={LOGO_QUADRANTS.TL.d} fill="currentColor" />
						<path d={LOGO_QUADRANTS.TR.d} fill="currentColor" />
						<path d={LOGO_QUADRANTS.BL.d} fill="currentColor" />
						<path d={LOGO_QUADRANTS.BR.d} fill="currentColor" />
					</svg>

					<div className="relative z-10 grid grid-cols-1 gap-10 lg:grid-cols-12 lg:items-center">
						<div className="lg:col-span-6 space-y-6">
							<div className="inline-flex items-center gap-2 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-inverse-secondary)]">
								<ShieldCheck size={14} aria-hidden="true" />
								Privacy &amp; safety
							</div>
							<h2
								className="m-0 font-medium leading-[1.06] tracking-[-0.03em]"
								style={{ fontSize: 'var(--sw-text-section)' }}
							>
								Your files.
								<br />
								Your decisions.
							</h2>
							<p className="m-0 text-[var(--text-inverse-secondary)] leading-relaxed max-w-lg">
								Storage Watch runs locally under standard user permissions. Note that while the desktop app makes zero network requests, this website is hosted on GitHub Pages and download links point to GitHub Releases.
							</p>
							<div className="flex flex-wrap items-center gap-3 pt-1">
								<button
									ref={triggerRef}
									type="button"
									onClick={() => setDialogOpen(true)}
									className="inline-flex items-center justify-center min-h-[44px] px-5 rounded-[13px] bg-[var(--text-inverse)] text-[var(--bg-inverse)] font-medium text-sm border-0 cursor-pointer hover:opacity-90 transition-opacity"
								>
									Preview confirmation dialog
								</button>
								<a
									href={SITE_CONFIG.securityModelUrl}
									target="_blank"
									rel="noopener noreferrer"
									className="inline-flex items-center justify-center min-h-[44px] px-5 rounded-[13px] border border-[var(--border-inverse)] bg-transparent text-[var(--text-inverse)] font-medium text-sm no-underline hover:opacity-80 transition-opacity"
								>
									Read security model ↗
								</a>
							</div>
						</div>

						<div className="lg:col-span-6 grid grid-cols-1 sm:grid-cols-2 gap-4">
							{PRINCIPLES.map((item) => (
								<div
									key={item.num}
									className="rounded-[20px] border border-[var(--border-inverse)] bg-[var(--bg-inverse-elevated)] p-5 space-y-2"
								>
									<span className="font-mono text-xs text-[var(--text-inverse-secondary)]">
										{item.num}
									</span>
									<h3 className="m-0 text-base font-medium">{item.title}</h3>
									<p className="m-0 text-xs leading-relaxed text-[var(--text-inverse-secondary)]">
										{item.body}
									</p>
								</div>
							))}
						</div>
					</div>
				</div>

				{dialogOpen && (
					<div
						className="fixed inset-0 z-[70] flex items-center justify-center p-4 bg-[var(--overlay-bg)]"
						role="dialog"
						aria-modal="true"
						aria-labelledby="privacy-dialog-title"
					>
						<div
							ref={dialogRef}
							className="w-full max-w-md rounded-[20px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 shadow-[var(--shadow-window)] space-y-4"
						>
							<div className="flex items-start justify-between gap-3">
								<div className="flex items-start gap-3">
									<div className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-full sw-pastel-yellow">
										<AlertTriangle size={18} aria-hidden="true" />
									</div>
									<div>
										<h3
											id="privacy-dialog-title"
											className="m-0 text-base font-semibold text-[var(--text-primary)]"
										>
											Sample confirmation dialog
										</h3>
										<p className="m-0 mt-1 text-xs text-[var(--text-secondary)]">
											Storage Watch always defaults keyboard focus to Cancel so an accidental Enter press cannot trigger cleanup.
										</p>
									</div>
								</div>
								<button
									type="button"
									onClick={() => setDialogOpen(false)}
									aria-label="Close preview dialog"
									className="bg-transparent border-0 p-1 text-[var(--text-muted)] cursor-pointer"
								>
									<X size={16} aria-hidden="true" />
								</button>
							</div>
							<div className="rounded-[12px] border border-[var(--border-default)] bg-[var(--bg-secondary)] p-3 font-mono text-xs text-[var(--text-primary)]">
								D:\Projects\sample-app\node_modules (2.4 GiB)
							</div>
							<div className="flex justify-end gap-2.5 pt-2">
								<button
									ref={cancelRef}
									type="button"
									onClick={() => setDialogOpen(false)}
									className="sw-btn-primary"
								>
									Cancel
								</button>
							</div>
						</div>
					</div>
				)}
			</div>
		</section>
	);
}
