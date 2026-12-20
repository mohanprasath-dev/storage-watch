import { useState } from 'react';
import { STORAGE_DEPLETION_TIMELINE } from '@/data/simulator-data';

export function StorageProblemSection() {
	const [selectedId, setSelectedId] = useState<string>('today');
	const active =
		STORAGE_DEPLETION_TIMELINE.find((item) => item.id === selectedId) ??
		STORAGE_DEPLETION_TIMELINE[3];

	return (
		<section className="sw-section">
			<div className="sw-container">
				<div className="grid grid-cols-1 gap-12 lg:grid-cols-12 lg:items-center">
					<div className="lg:col-span-5 space-y-5">
						<p className="m-0 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-muted)]">
							The quiet drift
						</p>
						<h2
							className="m-0 font-medium leading-[1.08] tracking-[-0.03em] text-[var(--text-primary)]"
							style={{ fontSize: 'var(--sw-text-section)' }}
						>
							Didn't I just free up space?
						</h2>
						<p className="m-0 text-[var(--sw-text-body)] leading-relaxed text-[var(--text-secondary)]">
							Free space rarely vanishes in one dramatic moment. Downloads pile up, video exports land in the wrong folder, and project build caches silently grow week after week.
						</p>
						<p className="m-0 text-[0.95rem] leading-relaxed text-[var(--text-secondary)]">
							Storage Watch records local snapshots over time so you can compare what actually changed instead of guessing.
						</p>
					</div>

					<div className="lg:col-span-7">
						<div className="rounded-[24px] border border-[var(--border-default)] bg-[var(--bg-surface)] p-6 md:p-8 shadow-[var(--shadow-card)]">
							<div className="flex flex-wrap items-center justify-between gap-2 pb-5 border-b border-[var(--border-default)]">
								<span className="text-sm font-medium text-[var(--text-primary)]">
									Illustrative free-space timeline
								</span>
								<span className="rounded-full bg-[var(--bg-secondary)] px-2.5 py-0.5 font-mono text-[11px] text-[var(--text-muted)]">
									Sample progression
								</span>
							</div>

							<div
								className="mt-6 space-y-4"
								role="group"
								aria-label="Select a day in the sample storage depletion timeline"
							>
								{STORAGE_DEPLETION_TIMELINE.map((point) => {
									const isSelected = point.id === active.id;
									const isLow = point.id === 'today';
									return (
										<button
											key={point.id}
											type="button"
											onClick={() => setSelectedId(point.id)}
											aria-pressed={isSelected}
											className={`w-full text-left rounded-[14px] p-3.5 border transition-colors cursor-pointer ${
												isSelected
													? 'border-[var(--border-strong)] bg-[var(--bg-secondary)]'
													: 'border-transparent hover:bg-[var(--bg-secondary)]/60'
											}`}
										>
											<div className="flex items-center justify-between text-sm mb-2">
												<span className="font-medium text-[var(--text-primary)]">
													{point.day}
												</span>
												<span className="font-mono text-xs flex items-center gap-2.5">
													{point.changeGiB !== 0 && (
														<span className="text-[var(--text-muted)]">
															{point.changeGiB} GiB
														</span>
													)}
													<span
														className={`font-semibold ${
															isLow ? 'text-[var(--status-warning)]' : 'text-[var(--text-primary)]'
														}`}
													>
														{point.freeGiB} GiB free
													</span>
												</span>
											</div>
											<div className="h-3 w-full rounded-full bg-[var(--bg-muted)] overflow-hidden">
												<div
													className="h-full rounded-full transition-all duration-500 ease-out"
													style={{
														width: `${point.barPercent}%`,
														backgroundColor: isLow
															? '#FFF1BC'
															: point.id === 'mon'
																? '#DFECD6'
																: point.id === 'wed'
																	? '#D6E5F5'
																	: '#E9DDF5',
														border: isLow ? '1px solid #C8A844' : 'none',
													}}
												/>
											</div>
										</button>
									);
								})}
							</div>

							<div
								className={`mt-6 rounded-[14px] p-4 border text-sm flex flex-col sm:flex-row sm:items-center sm:justify-between gap-2 ${
									active.id === 'today'
										? 'sw-pastel-yellow border-[#DFC467]'
										: 'bg-[var(--bg-secondary)] border-[var(--border-default)] text-[var(--text-primary)]'
								}`}
								aria-live="polite"
							>
								<span>
									<strong>{active.day}:</strong> {active.note}
								</span>
								<span className="font-mono text-xs shrink-0 font-medium">
									{active.freeGiB} GiB free
									{active.changeGiB !== 0 ? ` (${active.changeGiB} GiB)` : ''}
								</span>
							</div>
						</div>
					</div>
				</div>
			</div>
		</section>
	);
}
