export type ThemePreference = 'system' | 'light' | 'dark';
export type ResolvedTheme = 'light' | 'dark';

const STORAGE_KEY = 'sw-theme-pref';

export function getStoredThemePreference(): ThemePreference {
	try {
		const raw = localStorage.getItem(STORAGE_KEY);
		if (raw === 'light' || raw === 'dark' || raw === 'system') {
			return raw;
		}
	} catch {
		// localStorage may be unavailable or restricted
	}
	return 'system';
}

export function resolveTheme(pref: ThemePreference): ResolvedTheme {
	if (pref === 'light' || pref === 'dark') return pref;
	if (typeof window !== 'undefined' && window.matchMedia) {
		return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
	}
	return 'light';
}

export function applyTheme(pref: ThemePreference, persist = true): ResolvedTheme {
	const resolved = resolveTheme(pref);
	const root = document.documentElement;
	root.setAttribute('data-theme', resolved);
	root.setAttribute('data-theme-pref', pref);

	const metaTheme = document.querySelector('meta[name="theme-color"]');
	if (metaTheme) {
		metaTheme.setAttribute('content', resolved === 'dark' ? '#191A1D' : '#F8F8F6');
	}

	if (persist) {
		try {
			localStorage.setItem(STORAGE_KEY, pref);
		} catch {
			// Ignore restricted storage errors
		}
	}

	window.dispatchEvent(
		new CustomEvent('sw-theme-change', { detail: { pref, resolved } }),
	);
	return resolved;
}

export function initThemeController(): void {
	const initialPref = getStoredThemePreference();
	applyTheme(initialPref, false);

	// Sync all toggle buttons and footer theme selectors
	const syncControls = (pref: ThemePreference, resolved: ResolvedTheme) => {
		document.querySelectorAll<HTMLButtonElement>('[data-theme-toggle]').forEach((btn) => {
			btn.setAttribute('aria-label', `Switch to ${resolved === 'dark' ? 'light' : 'dark'} theme`);
			btn.setAttribute('data-current-theme', resolved);
		});

		document.querySelectorAll<HTMLButtonElement>('[data-theme-choice]').forEach((btn) => {
			const choice = btn.getAttribute('data-theme-choice');
			const active = choice === pref;
			btn.setAttribute('aria-pressed', active ? 'true' : 'false');
			btn.dataset.active = active ? 'true' : 'false';
		});
	};

	syncControls(initialPref, resolveTheme(initialPref));

	document.querySelectorAll<HTMLButtonElement>('[data-theme-toggle]').forEach((btn) => {
		btn.addEventListener('click', () => {
			const current = document.documentElement.getAttribute('data-theme') as ResolvedTheme;
			const next: ThemePreference = current === 'dark' ? 'light' : 'dark';
			const resolved = applyTheme(next, true);
			syncControls(next, resolved);
		});
	});

	document.querySelectorAll<HTMLButtonElement>('[data-theme-choice]').forEach((btn) => {
		btn.addEventListener('click', () => {
			const choice = btn.getAttribute('data-theme-choice') as ThemePreference | null;
			if (!choice) return;
			const resolved = applyTheme(choice, true);
			syncControls(choice, resolved);
		});
	});

	if (window.matchMedia) {
		const media = window.matchMedia('(prefers-color-scheme: dark)');
		const handleSystemChange = () => {
			if (getStoredThemePreference() === 'system') {
				const resolved = applyTheme('system', false);
				syncControls('system', resolved);
			}
		};
		media.addEventListener?.('change', handleSystemChange);
	}
}
