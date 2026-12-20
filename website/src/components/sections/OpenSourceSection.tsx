import { useState } from 'react';
import { ChevronDown, ChevronRight, FileText, Folder } from 'lucide-react';
import { SITE_CONFIG } from '@/config/site';
import { CURRENT_RELEASE } from '@/data/release';

const REPO_TREE = [
	{
		name: 'assets',
		desc: 'Brand geometry, bundled Geist fonts, and Lucide icons',
		children: ['brand/logo-geometry.json', 'fonts/Geist-OFL-LICENSE.txt', 'icons/lucide/'],
	},
	{
		name: 'src',
		desc: 'C# WPF desktop application source (.NET Framework 4.8)',
		children: ['Analysis.cs', 'DevIntel.cs', 'Duplicates.cs', 'Policy.cs', 'Scan.cs', 'Presentation/'],
	},
	{
		name: 'docs',
		desc: 'Architecture, design system, security model, and user guide',
		children: ['design-system/', 'security-model.md', 'user-guide.md', 'troubleshooting.md'],
	},
	{
		name: 'tests',
		desc: 'Automated regression and scanning accuracy verification',
		children: ['AnalysisTests.cs', 'FeatureTests.cs', 'Rc3Tests.cs', 'V3Tests.cs'],
	},
] as const;

export function OpenSourceSection() {
	const [openDir, setOpenDir] = useState<string>('src');

	return (
		<section className="sw-section">
			<div className="sw-container">
				<div className="grid grid-cols-1 gap-10 lg:grid-cols-12 lg:items-center">
					<div className="lg:col-span-5 space-y-5">
						<p className="m-0 font-mono text-xs uppercase tracking-[0.08em] text-[var(--text-muted)]">
							Open source
						</p>
						<h2
							className="m-0 font-medium leading-[1.06] tracking-[-0.03em] text-[var(--text-primary)]"
							style={{ fontSize: 'var(--sw-text-section)' }}
						>
							Open source.
							<br />
							Open to everyone.
						</h2>
						<p className="m-0 text-[var(--sw-text-body)] leading-relaxed text-[var(--text-secondary)]">
							Every scan routine, cleanup safeguard, and design token is public under the MIT License. Build offline from source with Windows' built-in C# compiler.
						</p>
						<div className="flex flex-wrap gap-2.5 pt-1">
							<a
								href={SITE_CONFIG.githubUrl}
								target="_blank"
								rel="noopener noreferrer"
								className="sw-btn-primary text-sm"
							>
								View on GitHub ↗
							</a>
							<a
								href={SITE_CONFIG.issuesUrl}
								target="_blank"
								rel="noopener noreferrer"
								className="sw-btn-secondary text-sm"
							>
								Report an issue
							</a>
							<a
								href={SITE_CONFIG.licenseUrl}
								target="_blank"
								rel="noopener noreferrer"
								className="sw-btn-secondary text-sm"
							>
								MIT License
							</a>
						</div>
					</div>

					<div className="lg:col-span-7">
						<div className="rounded-[24px] border border-[var(--border-default)] bg-[var(--bg-surface)] shadow-[var(--shadow-card)] overflow-hidden">
							<div className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--border-default)] bg-[var(--bg-secondary)] px-5 py-3.5">
								<div className="font-mono text-sm font-semibold text-[var(--text-primary)]">
									{SITE_CONFIG.repository}
								</div>
								<div className="flex items-center gap-2 font-mono text-[11px] text-[var(--text-muted)]">
									<span>C#</span>
									<span>·</span>
									<span>Windows</span>
									<span>·</span>
									<span>{CURRENT_RELEASE.tagName}</span>
									<span>·</span>
									<span>MIT</span>
								</div>
							</div>

							<div className="divide-y divide-[var(--border-default)]">
								{REPO_TREE.map((dir) => {
									const expanded = openDir === dir.name;
									return (
										<div key={dir.name}>
											<button
												type="button"
												onClick={() => setOpenDir(expanded ? '' : dir.name)}
												aria-expanded={expanded}
												className="w-full flex items-center justify-between gap-3 px-5 py-3.5 bg-transparent border-0 text-left cursor-pointer hover:bg-[var(--bg-secondary)]/55 transition-colors"
											>
												<span className="flex items-center gap-2.5">
													{expanded ? (
														<ChevronDown size={14} className="text-[var(--text-muted)]" />
													) : (
														<ChevronRight size={14} className="text-[var(--text-muted)]" />
													)}
													<Folder size={15} className="text-[var(--text-secondary)]" aria-hidden="true" />
													<code className="text-xs font-semibold text-[var(--text-primary)]">
														{dir.name}/
													</code>
												</span>
												<span className="hidden sm:inline text-xs text-[var(--text-muted)]">
													{dir.desc}
												</span>
											</button>
											{expanded && (
												<ul className="m-0 px-12 pb-3.5 pt-1 list-none space-y-1.5 bg-[var(--bg-secondary)]/30">
													{dir.children.map((file) => (
														<li key={file} className="flex items-center gap-2 font-mono text-xs text-[var(--text-secondary)]">
															<FileText size={12} className="opacity-60" aria-hidden="true" />
															<span>{file}</span>
														</li>
													))}
												</ul>
											)}
										</div>
									);
								})}
							</div>
						</div>
					</div>
				</div>
			</div>
		</section>
	);
}
