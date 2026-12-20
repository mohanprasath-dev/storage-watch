/**
 * Centralized motion controller for scroll reveals, sticky nav elevation,
 * pointer background lighting, and tab visibility pausing.
 * Respects prefers-reduced-motion strictly.
 */
export function initSiteMotion(): void {
	const prefersReduced =
		window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

	// Pause ambient animations when tab is hidden
	const updateVisibility = () => {
		document.documentElement.dataset.motion = document.hidden ? 'paused' : 'running';
	};
	document.addEventListener('visibilitychange', updateVisibility);
	updateVisibility();

	// Sticky navigation elevation on scroll
	const nav = document.querySelector<HTMLElement>('[data-site-nav]');
	if (nav) {
		const updateNav = () => {
			nav.dataset.scrolled = window.scrollY > 12 ? 'true' : 'false';
		};
		window.addEventListener('scroll', updateNav, { passive: true });
		updateNav();
	}

	// Reveal elements using IntersectionObserver
	const revealItems = Array.from(document.querySelectorAll<HTMLElement>('[data-reveal]'));
	if (prefersReduced || !('IntersectionObserver' in window)) {
		revealItems.forEach((el) => {
			el.setAttribute('data-reveal-state', 'visible');
		});
	} else {
		revealItems.forEach((el) => {
			const rect = el.getBoundingClientRect();
			if (rect.top < window.innerHeight * 0.92) {
				el.setAttribute('data-reveal-state', 'visible');
			} else {
				el.setAttribute('data-reveal-state', 'hidden');
			}
		});

		const observer = new IntersectionObserver(
			(entries) => {
				entries.forEach((entry) => {
					if (entry.isIntersecting) {
						const el = entry.target as HTMLElement;
						el.setAttribute('data-reveal-state', 'visible');
						observer.unobserve(el);
					}
				});
			},
			{ rootMargin: '0px 0px -8% 0px', threshold: 0.08 },
		);

		revealItems.forEach((el) => {
			if (el.getAttribute('data-reveal-state') === 'hidden') {
				observer.observe(el);
			}
		});
	}

	// Restrained ambient pointer lighting on fine-pointer desktops
	const finePointer =
		window.matchMedia && window.matchMedia('(hover: hover) and (pointer: fine)').matches;
	if (!prefersReduced && finePointer) {
		const bgSystems = document.querySelectorAll<HTMLElement>('[data-bg-system]');
		bgSystems.forEach((sys) => {
			const aura = sys.querySelector<HTMLElement>('[data-bg-pointer]');
			const host = sys.parentElement;
			if (!aura || !host) return;

			let rafId = 0;
			let targetX = 0;
			let targetY = 0;
			let curX = 0;
			let curY = 0;
			let active = false;

			const step = () => {
				curX += (targetX - curX) * 0.12;
				curY += (targetY - curY) * 0.12;
				aura.style.transform = `translate3d(${curX - 260}px, ${curY - 260}px, 0)`;
				if (active && (Math.abs(targetX - curX) > 0.4 || Math.abs(targetY - curY) > 0.4)) {
					rafId = requestAnimationFrame(step);
				} else {
					rafId = 0;
				}
			};

			host.addEventListener(
				'pointermove',
				(e: PointerEvent) => {
					const rect = host.getBoundingClientRect();
					targetX = e.clientX - rect.left;
					targetY = e.clientY - rect.top;
					if (!active) {
						active = true;
						curX = targetX;
						curY = targetY;
						aura.style.opacity = '1';
					}
					if (!rafId) rafId = requestAnimationFrame(step);
				},
				{ passive: true },
			);

			host.addEventListener(
				'pointerleave',
				() => {
					active = false;
					aura.style.opacity = '0';
				},
				{ passive: true },
			);
		});
	}

	// Lazy-register GSAP ScrollTrigger for progressive connector line drawing
	const progressLine = document.querySelector<SVGPathElement>('[data-steps-line]');
	if (progressLine && !prefersReduced) {
		import('gsap')
			.then(async ({ gsap }) => {
				const { ScrollTrigger } = await import('gsap/ScrollTrigger');
				gsap.registerPlugin(ScrollTrigger);
				const length = progressLine.getTotalLength();
				gsap.set(progressLine, { strokeDasharray: length, strokeDashoffset: length });
				gsap.to(progressLine, {
					strokeDashoffset: 0,
					ease: 'none',
					scrollTrigger: {
						trigger: progressLine.closest('section') || progressLine,
						start: 'top 72%',
						end: 'bottom 68%',
						scrub: 0.4,
					},
				});
			})
			.catch(() => {
				// Leave static line visible if chunk fails to load
			});
	}

	// Back-to-top links
	document.querySelectorAll<HTMLElement>('[data-back-to-top]').forEach((btn) => {
		btn.addEventListener('click', (e) => {
			e.preventDefault();
			window.scrollTo({
				top: 0,
				behavior: prefersReduced ? 'auto' : 'smooth',
			});
		});
	});
}
