/**
 * Single source of truth for the official Storage Watch v3.0 four-quadrant mark.
 * Geometry matches assets/brand/logo-geometry.json verbatim.
 * Top-right quadrant retains its flat top, flat right edge, and curved inner bottom-left corner.
 */
export const LOGO_VIEWBOX = '0 0 128 128';

export const LOGO_QUADRANTS = {
	TL: {
		id: 'quadrant-tl',
		d: 'M54,19A6,6 0 0 1 60,25V54A6,6 0 0 1 54,60H25A6,6 0 0 1 19,54A35,35 0 0 1 54,19Z',
		pastel: '#D6E5F5',
	},
	TR: {
		id: 'quadrant-tr',
		d: 'M73,19H104A5,5 0 0 1 109,24V55A5,5 0 0 1 104,60H93A25,25 0 0 1 68,35V24A5,5 0 0 1 73,19Z',
		pastel: '#DFECD6',
	},
	BL: {
		id: 'quadrant-bl',
		d: 'M25,68H54A6,6 0 0 1 60,74V103A6,6 0 0 1 54,109A35,35 0 0 1 19,74A6,6 0 0 1 25,68Z',
		pastel: '#FFF1BC',
	},
	BR: {
		id: 'quadrant-br',
		d: 'M74,68H103A6,6 0 0 1 109,74A35,35 0 0 1 74,109A6,6 0 0 1 68,103V74A6,6 0 0 1 74,68Z',
		pastel: '#E9DDF5',
	},
} as const;
